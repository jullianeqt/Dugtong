// Hospital search on the blood request form (Views/Shared/_HospitalSearch.cshtml, decision D-25).
// Uses Places API (New) Text Search (Place.searchByText, includedType "hospital", restricted to the
// Metro Manila rectangle). A search runs only when the user presses Search or Enter, not on every keystroke.
// Picking a result fills #Hospital, #Latitude, #Longitude (5 decimals) and #City (nearest centroid, only inside
// Metro Manila), moves the #map pin and announces it in #location-status. Works while the form step is hidden.
// Values from Google are written with textContent / value, never innerHTML. The server re-validates everything.
(function () {
    'use strict';

    function init() {
        const box = document.getElementById('hospital-search');
        if (!box || !window.DugMap || box.dataset.ready) return;
        box.dataset.ready = '1';

        const D = window.DugMap;
        const input = document.getElementById('hospital-search-q');
        const btn = document.getElementById('hospital-search-btn');
        const list = document.getElementById('hospital-search-results');
        const status = document.getElementById('hospital-search-status');
        const FIELDS = ['id', 'displayName', 'formattedAddress', 'location'];
        let seq = 0;

        function say(text) { status.textContent = text; }

        function hideList() { list.hidden = true; list.replaceChildren(); }

        function message(e) {
            const msg = String((e && (e.message || e.code)) || e || '');
            if ((window.dugtongMaps && window.dugtongMaps.authFailed) ||
                /RefererNotAllowed|ApiNotActivated|InvalidKey|API[_ ]?key|PERMISSION_DENIED|not authori[sz]ed|REQUEST_DENIED/i.test(msg)) {
                return 'Hospital search is unavailable (Google Maps refused the site key). Type the hospital name and drop a pin instead.';
            }
            if (/RESOURCE_EXHAUSTED|quota|OVER_QUERY_LIMIT/i.test(msg)) {
                return 'Hospital search is busy right now. Type the hospital name and drop a pin instead.';
            }
            if (!navigator.onLine || /network|fetch|could not load|loader is missing/i.test(msg)) {
                return 'We couldn\'t reach Google Maps. Check your connection, or type the name and drop a pin.';
            }
            return 'Hospital search didn\'t work. Type the hospital name and drop a pin instead.';
        }

        document.addEventListener('dugtong:maps-auth-failure', function () { hideList(); say(message(null)); });

        function search() {
            const q = input.value.trim();
            if (q.length < 3) { say('Type at least 3 letters of the hospital name.'); input.focus(); return; }
            const id = ++seq;
            hideList();
            btn.disabled = true;
            say('Searching...');

            D.loadPlaces().then(function (places) {
                if (!places || !places.Place || typeof places.Place.searchByText !== 'function') throw new Error('places-unsupported');
                const b = D.bounds;
                const request = {
                    textQuery: q,
                    fields: FIELDS,
                    includedType: 'hospital',
                    locationRestriction: { north: b.maxLat, south: b.minLat, east: b.maxLng, west: b.minLng },
                    language: 'en',
                    region: 'ph'
                };
                return places.Place.searchByText(request).catch(function (e) {
                    // Retry once without the optional language/region if this API build rejects them.
                    if (/InvalidValueError|unknown property|not a known/i.test(String((e && e.message) || e))) {
                        delete request.language;
                        delete request.region;
                        return places.Place.searchByText(request);
                    }
                    throw e;
                });
            }).then(function (resp) {
                if (id !== seq) return;
                const found = ((resp && resp.places) || []).map(function (p) {
                    const loc = p && p.location;
                    const lat = loc ? Number(typeof loc.lat === 'function' ? loc.lat() : loc.lat) : NaN;
                    const lng = loc ? Number(typeof loc.lng === 'function' ? loc.lng() : loc.lng) : NaN;
                    return { name: String(p.displayName || ''), address: String(p.formattedAddress || ''), lat: lat, lng: lng };
                }).filter(function (r) { return r.name && isFinite(r.lat) && isFinite(r.lng) && D.inside(r.lat, r.lng); }).slice(0, 6);

                if (found.length === 0) {
                    say('No hospitals in Metro Manila match "' + q + '". Try another name, or type it in and drop a pin.');
                    return;
                }
                found.forEach(function (r) {
                    const item = document.createElement('button');
                    item.type = 'button';
                    item.className = 'list-group-item list-group-item-action';
                    const name = document.createElement('strong');
                    name.className = 'd-block';
                    name.textContent = r.name;
                    const addr = document.createElement('span');
                    addr.className = 'small text-muted';
                    addr.textContent = r.address;
                    item.append(name, addr);
                    item.addEventListener('click', function () { pick(r); });
                    list.appendChild(item);
                });
                list.hidden = false;
                say(found.length + (found.length === 1 ? ' hospital found. Pick it' : ' hospitals found. Pick one') + ' to fill in the form.');
            }).catch(function (e) {
                if (id !== seq) return;
                console.warn('Hospital search failed', e);
                say(message(e));
            }).finally(function () { if (id === seq) btn.disabled = false; });
        }

        function setValue(el, value) {
            if (!el) return;
            el.value = value;
            el.dispatchEvent(new Event('input', { bubbles: true }));
            el.dispatchEvent(new Event('change', { bubbles: true }));
        }

        function pick(r) {
            setValue(document.getElementById('Hospital'), r.name.slice(0, 150));
            const lat = document.getElementById('Latitude'), lng = document.getElementById('Longitude');
            if (lat) lat.value = r.lat.toFixed(5);
            if (lng) lng.value = r.lng.toFixed(5);

            const city = D.nearestCity(r.lat, r.lng);
            const citySelect = document.getElementById('City');
            if (city && citySelect && Array.from(citySelect.options).some(function (o) { return o.value === String(city.id); })) {
                setValue(citySelect, String(city.id));
            }

            const mapEl = document.getElementById('map');
            if (mapEl) mapEl.dispatchEvent(new CustomEvent('dug:set-pin', { detail: { lat: r.lat, lng: r.lng, zoom: 16 } }));

            hideList();
            input.value = '';
            const text = 'Pinned ' + r.name + '. Check the pin and city before posting.';
            say(text);
            const locationStatus = document.getElementById('location-status');
            if (locationStatus) locationStatus.textContent = text;
        }

        btn.addEventListener('click', search);
        input.addEventListener('keydown', function (e) {
            if (e.key === 'Enter') { e.preventDefault(); search(); }   // never submit the request form from here
            else if (e.key === 'Escape') hideList();
        });
    }

    if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', init);
    else init();
})();
