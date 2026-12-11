// Hospital finder (/Hospitals). Leaflet + OpenStreetMap over wwwroot/data/hospitals-ph.json, a bundled
// OpenStreetMap extract of hospitals and blood banks in the Philippines (tools/Update-HospitalData.ps1).
// The map is limited to the Philippines (no panning or tile requests outside it). Search and filters run in
// the browser. Every value from the data file is written with textContent or DOM properties, never innerHTML.
(function () {
    'use strict';

    const root = document.getElementById('hospital-finder');
    if (!root || !window.DugMap) return;

    const D = window.DugMap;
    const $ = (id) => document.getElementById(id);
    const PH = { minLat: 4.0, maxLat: 21.5, minLng: 116.0, maxLng: 127.0 };
    const MANILA = { lat: 14.5995, lng: 120.9842 };
    const START_ZOOM = 12;
    const MIN_ZOOM = 5;
    const MAX_RESULTS = 50;

    const els = {
        form: $('hf-form'), query: $('hf-query'), locate: $('hf-locate'), status: $('hf-status'),
        loading: $('hf-loading'), empty: $('hf-empty'), emptyTitle: $('hf-empty-title'), emptyText: $('hf-empty-text'),
        error: $('hf-error'), errorText: $('hf-error-text'), retry: $('hf-retry'), results: $('hf-results'),
        map: $('hf-map'), area: $('hf-area'), template: $('hf-card-template')
    };
    const cityNames = JSON.parse(root.dataset.cityNames || '{}');   // MetroManilaCity value -> enum name
    const requestUrl = root.dataset.requestUrl || '';

    let map = null;
    let places = null;        // { name, lat, lng, kind, address, phone, er, key }, once the data file loaded
    let userLoc = null;       // { lat, lng } after "Near me"
    let meMarker = null;
    let results = [];         // { p, km, marker, card }
    let selected = -1;
    let quiet = false;        // the next moveend comes from our own setView/fitTo
    let quietTimer = 0;

    const normalize = (s) => String(s).normalize('NFD').replace(/[\u0300-\u036f]/g, '').toLowerCase();
    const setStatus = (text) => { els.status.textContent = text; };

    // ----- map -----

    const mapReady = D.create(els.map, { center: MANILA, zoom: START_ZOOM, bounds: PH, minZoom: MIN_ZOOM })
        .then(function (m) {
            map = m;
            map.raw.on('moveend', function () {
                if (quiet) { quiet = false; return; }
                if (!els.query.value.trim()) els.area.hidden = false;
            });
            return m;
        })
        .catch(function (e) {
            console.warn('Map failed to load', e);
            D.mapUnavailable(els.map, 'The map could not load. You can still use the list.');
            return null;
        });

    function quietly(fn) {
        quiet = true;
        clearTimeout(quietTimer);
        quietTimer = setTimeout(function () { quiet = false; }, 1500);
        fn();
    }

    // ----- UI states -----

    function show(state) {
        els.loading.hidden = state !== 'loading';
        els.empty.hidden = state !== 'empty';
        els.error.hidden = state !== 'error';
        els.results.hidden = state !== 'results';
        root.setAttribute('aria-busy', state === 'loading' ? 'true' : 'false');
    }

    // ----- data -----

    function loadData() {
        return fetch(root.dataset.dataUrl).then(function (resp) {
            if (!resp.ok) throw new Error('HTTP ' + resp.status);
            return resp.json();
        }).then(function (json) {
            if (!json || !Array.isArray(json.places)) throw new Error('Unexpected data file');
            return json.places.map(function (row) {
                return {
                    name: String(row[0]), lat: Number(row[1]), lng: Number(row[2]),
                    kind: row[3] === 'b' ? 'bloodbank' : 'hospital',
                    address: row[4] ? String(row[4]) : '', phone: row[5] ? String(row[5]) : '', er: row[6] === 1,
                    key: normalize(row[0] + ' ' + (row[4] || ''))
                };
            });
        });
    }

    function start() {
        show('loading');
        setStatus('Loading hospitals...');
        Promise.all([loadData(), mapReady]).then(function (r) {
            places = r[0];
            refresh();
        }).catch(function (e) {
            console.warn('Hospital data failed to load', e);
            els.errorText.textContent = 'The hospital list couldn\'t load. Check your connection and try again.';
            show('error');
            setStatus('');
        });
    }

    // ----- search -----

    function selectedType() {
        const checked = root.querySelector('input[name="hf-type"]:checked');
        return checked ? checked.value : 'all';
    }

    function refresh() {
        if (!places) return;   // still loading; start() refreshes when the data arrives
        const raw = els.query.value.trim();
        const q = normalize(raw);
        const type = selectedType();
        let pool = type === 'all' ? places : places.filter((p) => p.kind === type);
        const c = map ? map.raw.getCenter() : null;
        const ref = userLoc || (c ? { lat: c.lat, lng: c.lng } : MANILA);

        if (q) pool = pool.filter((p) => p.key.includes(q));
        else if (map) {
            const view = map.raw.getBounds();
            pool = pool.filter((p) => view.contains([p.lat, p.lng]));
        }

        const total = pool.length;
        const list = pool.map((p) => ({ p: p, km: D.haversineKm(ref, p), marker: null, card: null }))
            .sort((a, b) => a.km - b.km)
            .slice(0, MAX_RESULTS);
        const more = total > MAX_RESULTS ? ' · showing the ' + MAX_RESULTS + ' nearest' : '';

        render(list);
        els.area.hidden = true;

        if (q) {
            setStatus(total + (total === 1 ? ' result' : ' results') + ' for "' + raw + '"' + more);
            if (!total) showEmpty('No results for "' + raw + '"', 'Check the spelling or try a city name.');
            if (map && list.length) {
                const points = list.map((r) => ({ lat: r.p.lat, lng: r.p.lng }));
                if (userLoc) points.push(userLoc);
                quietly(function () { map.fitTo(points, 15); });
            }
        } else {
            setStatus(total + (map ? ' in this area' : (total === 1 ? ' place' : ' places')) + more);
            if (!total) {
                showEmpty(type === 'bloodbank' ? 'No blood banks in this area' : 'No hospitals in this area', 'Zoom out or move the map.');
            }
        }
    }

    function showEmpty(title, text) {
        els.emptyTitle.textContent = title;
        els.emptyText.textContent = text;
        show('empty');
    }

    // ----- results -----

    function field(node, name) { return node.querySelector('[data-f="' + name + '"]'); }

    function directionsUrl(p) {
        return 'https://www.google.com/maps/dir/?' +
            new URLSearchParams({ api: '1', destination: p.lat.toFixed(6) + ',' + p.lng.toFixed(6) }).toString();
    }

    function requestLink(p) {
        const params = new URLSearchParams({ hospital: p.name.slice(0, 150), lat: p.lat.toFixed(5), lng: p.lng.toFixed(5) });
        const city = D.nearestCity(p.lat, p.lng);
        if (city && cityNames[city.id]) params.set('city', cityNames[city.id]);
        return requestUrl + '?' + params.toString();
    }

    function render(list) {
        results.forEach(function (r) { if (r.marker) r.marker.remove(); });
        els.results.replaceChildren();
        selected = -1;
        results = list;

        const frag = document.createDocumentFragment();
        results.forEach(function (r, i) {
            r.card = buildCard(r, i);
            frag.appendChild(r.card.item);
            if (map) {
                r.marker = map.addMarker({
                    lat: r.p.lat, lng: r.p.lng, kind: r.p.kind, text: String(i + 1), title: r.p.name,
                    onClick: function () { select(i, { scrollCard: true }); }
                });
            }
        });
        els.results.appendChild(frag);
        if (results.length) show('results');
    }

    function buildCard(r, i) {
        const p = r.p;
        const item = els.template.content.firstElementChild.cloneNode(true);
        const article = item.querySelector('article');

        const pin = field(item, 'num');
        pin.textContent = String(i + 1);
        if (p.kind === 'bloodbank') pin.classList.replace('is-hospital', 'is-bloodbank');
        field(item, 'name').textContent = p.name;

        const address = field(item, 'address');
        if (p.address) address.textContent = p.address;
        else address.hidden = true;

        const dist = field(item, 'distance');
        if (userLoc) { dist.textContent = D.formatKm(r.km) + ' away'; dist.hidden = false; }
        field(item, 'bloodbank').hidden = p.kind !== 'bloodbank';
        field(item, 'er').hidden = !p.er;
        field(item, 'tags').hidden = !userLoc && p.kind !== 'bloodbank' && !p.er;

        const dir = field(item, 'directions');
        dir.href = directionsUrl(p);
        dir.setAttribute('aria-label', 'Directions to ' + p.name + ' (opens Google Maps)');

        const dial = p.phone.replace(/[^\d+]/g, '');
        if ((dial.match(/\d/g) || []).length >= 7) {
            const call = field(item, 'call');
            call.href = 'tel:' + dial;
            call.setAttribute('aria-label', 'Call ' + p.name);
            call.hidden = false;
        }

        const req = field(item, 'request');
        if (req && requestUrl && D.inside(p.lat, p.lng)) {
            req.href = requestLink(p);
            req.setAttribute('aria-label', 'Request blood at ' + p.name);
            req.hidden = false;
        }

        article.addEventListener('click', function (e) {
            if (e.target.closest('a')) return;
            select(i, { pan: true });
        });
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
            quietly(function () { map.setView(r.p.lat, r.p.lng, 16); });
            // On narrow screens the map sits above the list; bring it into view.
            if (window.matchMedia && !window.matchMedia('(min-width: 992px)').matches) {
                els.map.scrollIntoView({ behavior: 'smooth', block: 'center' });
            }
        }
        if (opts.scrollCard) r.card.article.scrollIntoView({ behavior: 'smooth', block: 'nearest' });
        setStatus('Selected: ' + r.p.name + (userLoc ? ', ' + D.formatKm(r.km) + ' away' : ''));
    }

    // ----- inputs -----

    els.locate.addEventListener('click', function () {
        if (!navigator.geolocation) {
            setStatus('Location is not supported by this browser. Search by name instead.');
            els.query.focus();
            return;
        }
        els.locate.disabled = true;
        setStatus('Waiting for your permission...');
        navigator.geolocation.getCurrentPosition(function (pos) {
            els.locate.disabled = false;
            const lat = pos.coords.latitude, lng = pos.coords.longitude;
            if (lat < PH.minLat || lat > PH.maxLat || lng < PH.minLng || lng > PH.maxLng) {
                setStatus('Your location is outside the Philippines. Search by name instead.');
                els.query.focus();
                return;
            }
            userLoc = { lat: lat, lng: lng };
            if (map) {
                if (meMarker) meMarker.remove();
                meMarker = map.addMarker({ lat: lat, lng: lng, kind: 'me', title: 'You are here (approx.)' });
                // No animation: refresh() below must read the new view's bounds, not the one being animated away from.
                quietly(function () { map.raw.setView([lat, lng], 14, { animate: false }); });
            }
            refresh();
        }, function (err) {
            els.locate.disabled = false;
            const code = err && err.code;
            setStatus(code === 1
                ? 'Location permission was denied. Search by name instead.'
                : code === 3
                    ? 'Getting your location took too long. Try again, or search by name instead.'
                    : 'Your location is unavailable right now. Search by name instead.');
            els.query.focus();
        }, { enableHighAccuracy: false, timeout: 10000, maximumAge: 60000 });
    });

    let typing = 0;
    els.query.addEventListener('input', function () {
        clearTimeout(typing);
        typing = setTimeout(refresh, 250);
    });
    els.form.addEventListener('submit', function (e) {
        e.preventDefault();
        clearTimeout(typing);
        refresh();
    });
    root.querySelectorAll('input[name="hf-type"]').forEach(function (r) { r.addEventListener('change', refresh); });
    els.area.addEventListener('click', refresh);
    els.retry.addEventListener('click', start);

    start();
})();
