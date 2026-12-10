// Hospital finder (/Hospitals, decision D-25). Uses Places API (New) through the Maps JavaScript API:
//   Place.searchNearby  - hospitals within 2/5/10 km of the user's location or a city centroid
//   Place.searchByText  - a name search (or "blood bank") restricted to the Metro Manila rectangle
// Only "Pro" fields are requested for the list. Phone, hours and website ("Enterprise" fields) are fetched
// with place.fetchFields only when the user opens Details on one result.
// Every value from Google is written with textContent or DOM properties, never innerHTML.
(function () {
    'use strict';

    const root = document.getElementById('hospital-finder');
    if (!root || !window.DugMap) return;

    const D = window.DugMap;
    const $ = (id) => document.getElementById(id);
    const LIST_FIELDS = ['id', 'displayName', 'formattedAddress', 'location', 'googleMapsURI', 'businessStatus'];
    const DETAIL_FIELDS = ['nationalPhoneNumber', 'regularOpeningHours', 'websiteURI'];
    const MANILA = { lat: 14.5995, lng: 120.9842 };

    const els = {
        form: $('hf-form'), locate: $('hf-locate'), city: $('hf-city'), radius: $('hf-radius'),
        query: $('hf-query'), bloodBank: $('hf-bloodbank'), status: $('hf-status'),
        loading: $('hf-loading'), empty: $('hf-empty'), emptyTitle: $('hf-empty-title'), emptyText: $('hf-empty-text'),
        widen: $('hf-widen'), error: $('hf-error'), errorText: $('hf-error-text'), retry: $('hf-retry'),
        start: $('hf-start'), results: $('hf-results'), map: $('hf-map'), mapAnchor: $('hf-map-anchor'),
        template: $('hf-card-template')
    };
    const requestUrl = root.dataset.requestUrl || '';

    // MetroManilaCity value -> enum name, from the server-rendered city select.
    const cityNames = {};
    Array.from(els.city.options).forEach(function (o) { if (o.dataset.id) cityNames[o.dataset.id] = o.value; });

    let map = null;
    let originMarker = null;
    let origin = null;        // { lat, lng, label, kind: 'me' | 'city' }
    let results = [];         // { place, name, lat, lng, km, marker, card }
    let selected = -1;
    let seq = 0;              // ignores responses to searches that were replaced by a newer one
    let lastSearch = null;    // re-run by "Try again"

    const mapReady = D.create(els.map, { center: MANILA, zoom: 11 })
        .then(function (m) { map = m; return m; })
        .catch(function (e) {
            console.warn('Map failed to load', e);
            D.mapUnavailable(els.map, 'The map could not load. You can still use the list.');
            return null;
        });

    document.addEventListener('dugtong:maps-auth-failure', function () {
        showError(new Error('API key rejected'), true);
    });

    // ----- UI states -----

    function setStatus(text) { els.status.textContent = text; }

    function show(state) {
        els.loading.hidden = state !== 'loading';
        els.empty.hidden = state !== 'empty';
        els.error.hidden = state !== 'error';
        els.start.hidden = state !== 'start';
        els.results.hidden = state !== 'results';
        root.setAttribute('aria-busy', state === 'loading' ? 'true' : 'false');
    }

    function errorMessage(e, authFailed) {
        const msg = String((e && (e.message || e.code)) || e || '');
        if (authFailed || (window.dugtongMaps && window.dugtongMaps.authFailed) ||
            /RefererNotAllowed|ApiNotActivated|InvalidKey|ApiTargetBlocked|API[_ ]?key|PERMISSION_DENIED|not authori[sz]ed|REQUEST_DENIED/i.test(msg)) {
            return 'Google Maps refused this request. An administrator needs to check the site\'s API key ' +
                '(allowed websites, and that the Maps JavaScript API and Places API (New) are enabled).';
        }
        if (/RESOURCE_EXHAUSTED|quota|OVER_QUERY_LIMIT|rate limit/i.test(msg)) {
            return 'Hospital search has reached its usage limit for now. Please try again later.';
        }
        if (!navigator.onLine || /network|fetch|could not load|timed? ?out|loader is missing/i.test(msg)) {
            return 'We couldn\'t reach Google Maps. Check your internet connection and try again.';
        }
        if (/places-unsupported/.test(msg)) {
            return 'This browser couldn\'t run hospital search. Please update it or try another browser.';
        }
        return 'Something went wrong while searching. Please try again.';
    }

    function showError(e, authFailed) {
        console.warn('Hospital search failed', e);
        clearResults();
        els.errorText.textContent = errorMessage(e, authFailed);
        els.retry.hidden = !!authFailed;
        show('error');
        setStatus('Hospital search is unavailable right now.');
    }

    // ----- origin -----

    function setOrigin(o) {
        origin = o;
        if (originMarker) { originMarker.remove(); originMarker = null; }
        if (map && o.kind === 'me') {
            originMarker = map.addMarker({ lat: o.lat, lng: o.lng, kind: 'me', title: 'You are here (approx.)' });
        }
    }

    els.locate.addEventListener('click', function () {
        if (!navigator.geolocation) {
            setStatus('Location is not supported by this browser. Choose a city instead.');
            els.city.focus();
            return;
        }
        els.locate.disabled = true;
        setStatus('Waiting for your permission...');
        navigator.geolocation.getCurrentPosition(function (pos) {
            els.locate.disabled = false;
            const lat = pos.coords.latitude, lng = pos.coords.longitude;
            if (!D.inside(lat, lng)) {
                setStatus('You seem to be outside Metro Manila. DUG+ONG covers Metro Manila only, so choose a city instead.');
                els.city.focus();
                return;
            }
            els.city.value = '';
            setOrigin({ lat: lat, lng: lng, label: 'your location', kind: 'me' });
            searchNearby();
        }, function (err) {
            els.locate.disabled = false;
            const code = err && err.code;
            setStatus(code === 1
                ? 'Location permission was denied. Choose a city instead.'
                : code === 3
                    ? 'Getting your location took too long. Try again, or choose a city instead.'
                    : 'Your location is unavailable right now. Choose a city instead.');
            els.city.focus();
        }, { enableHighAccuracy: false, timeout: 10000, maximumAge: 60000 });
    });

    els.city.addEventListener('change', function () {
        const opt = els.city.selectedOptions[0];
        if (!opt || !opt.value) return;
        setOrigin({
            lat: parseFloat(opt.dataset.lat), lng: parseFloat(opt.dataset.lng),
            label: opt.textContent + ' (city center)', kind: 'city'
        });
        searchNearby();
    });

    els.radius.addEventListener('change', function () {
        if (origin && lastSearch && lastSearch.kind === 'nearby') searchNearby();
    });

    els.widen.addEventListener('click', function () {
        els.radius.value = '10';
        searchNearby();
    });

    els.retry.addEventListener('click', function () { if (lastSearch) lastSearch.run(); });

    els.form.addEventListener('submit', function (e) {
        e.preventDefault();
        const q = els.query.value.trim();
        if (els.bloodBank.checked) { searchText(q ? 'blood bank ' + q : 'blood bank', true); return; }
        if (q) { searchText(q, false); return; }
        if (origin) { searchNearby(); return; }
        setStatus('Type a hospital name, use your location, or choose a city.');
        els.query.focus();
    });

    els.bloodBank.addEventListener('change', function () {
        const q = els.query.value.trim();
        if (els.bloodBank.checked) searchText(q ? 'blood bank ' + q : 'blood bank', true);
        else if (q) searchText(q, false);
        else if (origin) searchNearby();
    });

    // ----- Places searches -----

    // Some optional request properties could be rejected by an older API build; retry once without them.
    function callPlaces(fn, request) {
        return fn(request).catch(function (e) {
            const msg = String((e && e.message) || e);
            if (/InvalidValueError|unknown property|not a known/i.test(msg) && ('language' in request || 'region' in request)) {
                const copy = Object.assign({}, request);
                delete copy.language;
                delete copy.region;
                return fn(copy);
            }
            throw e;
        });
    }

    function radiusKm() { return parseInt(els.radius.value, 10) || 5; }

    function searchNearby() {
        if (!origin) return;
        const id = ++seq;
        const km = radiusKm();
        const where = 'within ' + km + ' km of ' + origin.label;
        lastSearch = { kind: 'nearby', run: searchNearby };
        clearResults();
        show('loading');
        setStatus('Looking for hospitals ' + where + '...');

        Promise.all([D.loadPlaces(), mapReady]).then(function (libs) {
            const places = libs[0];
            if (!places || !places.Place || typeof places.Place.searchNearby !== 'function') throw new Error('places-unsupported');
            const rank = (places.SearchNearbyRankPreference && places.SearchNearbyRankPreference.DISTANCE) || 'DISTANCE';
            if (map && origin.kind === 'me' && !originMarker) setOrigin(origin);
            return callPlaces(places.Place.searchNearby.bind(places.Place), {
                fields: LIST_FIELDS,
                locationRestriction: { center: { lat: origin.lat, lng: origin.lng }, radius: km * 1000 },
                includedPrimaryTypes: ['hospital'],
                maxResultCount: 20,
                rankPreference: rank,
                language: 'en',
                region: 'ph'
            });
        }).then(function (resp) {
            if (id !== seq) return;
            render(resp && resp.places, {
                found: where,
                emptyTitle: 'No hospitals found within ' + km + ' km',
                emptyText: km < 10 ? 'Try a bigger radius.' : 'Try another city, or search by name.',
                canWiden: km < 10
            });
        }).catch(function (e) { if (id === seq) showError(e); });
    }

    function searchText(query, bloodBank) {
        const id = ++seq;
        const label = bloodBank ? 'blood banks' : 'hospitals matching "' + query + '"';
        lastSearch = { kind: 'text', run: function () { searchText(query, bloodBank); } };
        clearResults();
        show('loading');
        setStatus('Looking for ' + label + ' in Metro Manila...');

        Promise.all([D.loadPlaces(), mapReady]).then(function (libs) {
            const places = libs[0];
            if (!places || !places.Place || typeof places.Place.searchByText !== 'function') throw new Error('places-unsupported');
            const b = D.bounds;
            const request = {
                textQuery: query,
                fields: LIST_FIELDS,
                // Text Search only accepts a rectangle as a restriction: the Metro Manila box.
                locationRestriction: { north: b.maxLat, south: b.minLat, east: b.maxLng, west: b.minLng },
                language: 'en',
                region: 'ph'
            };
            if (!bloodBank) request.includedType = 'hospital';
            return callPlaces(places.Place.searchByText.bind(places.Place), request);
        }).then(function (resp) {
            if (id !== seq) return;
            render(resp && resp.places, {
                found: 'in Metro Manila' + (origin ? ', nearest to ' + origin.label + ' first' : ''),
                emptyTitle: bloodBank ? 'No blood banks found' : 'No hospitals match "' + query + '"',
                emptyText: 'Try another name, or use your location to see hospitals nearby.',
                canWiden: false
            });
        }).catch(function (e) { if (id === seq) showError(e); });
    }

    // ----- results -----

    const coord = (v) => (typeof v === 'function' ? v() : v);

    function clearResults() {
        results.forEach(function (r) { if (r.marker) r.marker.remove(); });
        results = [];
        selected = -1;
        els.results.replaceChildren();
        if (map) map.closeInfo();
    }

    function render(places, text) {
        clearResults();
        const list = (Array.isArray(places) ? places : []).map(function (p) {
            const loc = p && p.location;
            const lat = loc ? coord(loc.lat) : NaN, lng = loc ? coord(loc.lng) : NaN;
            return { place: p, name: String(p.displayName || 'Unnamed place'), lat: Number(lat), lng: Number(lng), km: null };
        }).filter(function (r) {
            return isFinite(r.lat) && isFinite(r.lng) && D.inside(r.lat, r.lng) &&
                r.place.businessStatus !== 'CLOSED_PERMANENTLY';
        });

        if (origin) {
            list.forEach(function (r) { r.km = D.haversineKm(origin, r); });
            list.sort(function (a, b) { return a.km - b.km; });
        }

        if (list.length === 0) {
            els.emptyTitle.textContent = text.emptyTitle;
            els.emptyText.textContent = text.emptyText;
            els.widen.hidden = !text.canWiden;
            show('empty');
            setStatus(text.emptyTitle + '.');
            if (map && origin) map.setView(origin.lat, origin.lng, 13);
            return;
        }

        results = list;
        const frag = document.createDocumentFragment();
        results.forEach(function (r, i) {
            r.card = buildCard(r, i);
            frag.appendChild(r.card.item);
            if (map) {
                r.marker = map.addMarker({
                    lat: r.lat, lng: r.lng, kind: 'hospital', text: String(i + 1), title: r.name,
                    onClick: function () { select(i, { scrollCard: true }); }
                });
            }
        });
        els.results.appendChild(frag);
        show('results');
        setStatus(results.length + (results.length === 1 ? ' place found ' : ' places found ') + text.found + '.');

        if (map) {
            const points = results.map(function (r) { return { lat: r.lat, lng: r.lng }; });
            if (origin) points.push({ lat: origin.lat, lng: origin.lng });
            map.fitTo(points, 16);
        }
    }

    function field(node, name) { return node.querySelector('[data-f="' + name + '"]'); }

    function directionsUrl(r) {
        const params = new URLSearchParams({ api: '1', destination: r.lat.toFixed(6) + ',' + r.lng.toFixed(6) });
        if (r.place.id) params.set('destination_place_id', r.place.id);
        return 'https://www.google.com/maps/dir/?' + params.toString();
    }

    function requestLink(r) {
        const params = new URLSearchParams({ hospital: r.name.slice(0, 150), lat: r.lat.toFixed(5), lng: r.lng.toFixed(5) });
        const city = D.nearestCity(r.lat, r.lng);
        if (city && cityNames[city.id]) params.set('city', cityNames[city.id]);
        return requestUrl + '?' + params.toString();
    }

    function buildCard(r, i) {
        const item = els.template.content.firstElementChild.cloneNode(true);
        const article = item.querySelector('article');
        article.id = 'hf-place-' + i;
        field(item, 'num').textContent = String(i + 1);
        field(item, 'name').textContent = r.name;
        field(item, 'address').textContent = String(r.place.formattedAddress || 'Address not listed');

        const dist = field(item, 'distance');
        if (r.km !== null) dist.textContent = D.formatKm(r.km) + ' away';
        else dist.hidden = true;

        const status = field(item, 'status');
        if (r.place.businessStatus === 'CLOSED_TEMPORARILY') {
            status.textContent = 'Temporarily closed';
            status.classList.add('chip-amber');
            status.hidden = false;
        } else if (r.place.businessStatus === 'OPERATIONAL') {
            status.textContent = 'Operating';
            status.classList.add('chip-ok');
            status.hidden = false;
        }

        field(item, 'directions').href = directionsUrl(r);
        field(item, 'directions').setAttribute('aria-label', 'Directions to ' + r.name + ' (opens Google Maps)');
        const req = field(item, 'request');
        if (req) {
            if (requestUrl) { req.href = requestLink(r); req.setAttribute('aria-label', 'Request blood at ' + r.name); }
            else req.remove();
        }

        item.querySelector('[data-act="map"]').addEventListener('click', function () { select(i, { pan: true }); });
        const detailsBtn = item.querySelector('[data-act="details"]');
        detailsBtn.addEventListener('click', function () { toggleDetails(r, item, detailsBtn); });
        return { item: item, article: article };
    }

    function select(i, opts) {
        opts = opts || {};
        if (selected >= 0 && results[selected]) {
            results[selected].card.article.classList.remove('is-selected');
            if (results[selected].marker) results[selected].marker.setSelected(false);
        }
        selected = i;
        const r = results[i];
        if (!r) return;
        r.card.article.classList.add('is-selected');
        if (r.marker) r.marker.setSelected(true);
        if (opts.pan && map) {
            map.setView(r.lat, r.lng, 16);
            // On narrow screens the map sits above the list; bring it into view.
            if (window.matchMedia && !window.matchMedia('(min-width: 992px)').matches) {
                els.mapAnchor.scrollIntoView({ behavior: 'smooth', block: 'center' });
            }
        }
        if (opts.scrollCard) {
            r.card.article.scrollIntoView({ behavior: 'smooth', block: 'nearest' });
            r.card.article.focus({ preventScroll: true });
        }
        setStatus('Selected: ' + r.name + (r.km !== null ? ', ' + D.formatKm(r.km) + ' away' : '') + '.');
    }

    function safeHttpUrl(value) {
        try {
            const u = new URL(String(value));
            return u.protocol === 'https:' || u.protocol === 'http:' ? u : null;
        } catch (e) { return null; }
    }

    function link(href, text) {
        const a = document.createElement('a');
        a.href = href;
        a.textContent = text;
        a.target = '_blank';
        a.rel = 'noopener noreferrer';
        return a;
    }

    function toggleDetails(r, item, btn) {
        const box = field(item, 'details');
        const open = box.hidden;
        box.hidden = !open;
        btn.setAttribute('aria-expanded', open ? 'true' : 'false');
        if (!open || r.detailsLoaded || r.detailsLoading) return;

        const statusEl = field(item, 'details-status');
        const listEl = field(item, 'details-list');
        statusEl.hidden = false;
        statusEl.textContent = 'Loading phone and hours...';
        r.detailsLoading = true;

        const p = r.place;
        const pending = p && typeof p.fetchFields === 'function'
            ? p.fetchFields({ fields: DETAIL_FIELDS })
            : Promise.reject(new Error('places-unsupported'));
        pending.then(function () {
            r.detailsLoaded = true;
            const phone = field(item, 'phone'), hours = field(item, 'hours'), web = field(item, 'website');

            const number = p.nationalPhoneNumber ? String(p.nationalPhoneNumber) : '';
            const dial = number.replace(/[^\d+]/g, '');
            if (dial) {
                const a = document.createElement('a');
                a.href = 'tel:' + dial;
                a.textContent = number;
                phone.replaceChildren(a);
            } else phone.textContent = 'Not listed';

            const days = p.regularOpeningHours && Array.isArray(p.regularOpeningHours.weekdayDescriptions)
                ? p.regularOpeningHours.weekdayDescriptions : [];
            if (days.length) {
                const ul = document.createElement('ul');
                ul.className = 'hf-hours';
                days.forEach(function (d) { const li = document.createElement('li'); li.textContent = String(d); ul.appendChild(li); });
                hours.replaceChildren(ul);
            } else hours.textContent = 'Not listed (many hospitals are open 24 hours, but call to check)';

            const site = safeHttpUrl(p.websiteURI);
            if (site) web.replaceChildren(link(site.href, site.hostname));
            else web.textContent = 'Not listed';

            const gmaps = safeHttpUrl(p.googleMapsURI);
            if (gmaps) {
                const more = document.createElement('p');
                more.className = 'small mt-2 mb-0';
                more.appendChild(link(gmaps.href, 'Open in Google Maps'));
                box.appendChild(more);
            }

            listEl.hidden = false;
            statusEl.textContent = '';
            statusEl.hidden = true;
        }).catch(function (e) {
            console.warn('Place details failed', e);
            statusEl.textContent = errorMessage(e) + ' Close and reopen Details to retry.';
        }).finally(function () { r.detailsLoading = false; });
    }

    show('start');
})();
