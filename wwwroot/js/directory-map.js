// Directory maps (/BloodBanks, /BloodDrives, /BloodDrives/{id}): one DugMap limited to the page's bounds, with a pin
// per located card. The server-rendered cards work without this script; it adds the map, "View on map" and, on the blood
// banks page, "Use my location" (sorts the cards by straight-line distance). Values from data-markers are written
// with textContent only, never innerHTML.
(function () {
    'use strict';

    const mapEl = document.querySelector('[data-directory-map]');
    const D = window.DugMap;
    if (!mapEl || !D) return;

    const num = (v) => parseFloat(v);
    const box = {
        minLat: num(mapEl.dataset.minLat), maxLat: num(mapEl.dataset.maxLat),
        minLng: num(mapEl.dataset.minLng), maxLng: num(mapEl.dataset.maxLng)
    };
    const center = { lat: num(mapEl.dataset.centerLat), lng: num(mapEl.dataset.centerLng) };
    const strictBounds = mapEl.dataset.strictBounds === 'true';
    const list = document.querySelector('[data-directory-list]');
    const status = document.querySelector('[data-directory-status]');
    const locateBtn = document.querySelector('[data-locate]');
    // The map sits beside the list on wide screens (and, for blood banks, on tablets) and below it otherwise.
    const mapBesideList = () => !!list && mapEl.getBoundingClientRect().left >= list.getBoundingClientRect().right - 1;
    const reduceMotion = window.matchMedia('(prefers-reduced-motion: reduce)');
    const PIN_TEXT = { bloodbank: 'B', drive: 'D' };

    let data = [];
    try { data = JSON.parse(mapEl.dataset.markers || '[]'); } catch (e) { data = []; }
    if (!Array.isArray(data)) data = [];
    data = data.filter((m) => m && typeof m.lat === 'number' && typeof m.lng === 'number' && PIN_TEXT[m.kind]);

    const entries = new Map();   // String(id) -> { data, card, marker }
    let map = null;
    let selected = null;
    let meMarker = null;

    const setStatus = (text) => { if (status) status.textContent = text; };
    const scrollBehavior = () => (reduceMotion.matches ? 'auto' : 'smooth');
    const insideBox = (p) => p.lat >= box.minLat && p.lat <= box.maxLat && p.lng >= box.minLng && p.lng <= box.maxLng;
    const mapButtons = () => document.querySelectorAll('[data-show-on-map]');

    function cardOf(id) {
        return list ? list.querySelector('[data-marker-id="' + CSS.escape(String(id)) + '"]') : null;
    }

    function popupNode(m) {
        const node = document.createElement('div');
        node.className = 'dir-popup';
        const title = document.createElement('strong');
        title.textContent = m.label || '';
        node.appendChild(title);
        if (typeof m.sub === 'string' && m.sub) {
            const sub = document.createElement('span');
            sub.textContent = m.sub;
            node.appendChild(sub);
        }
        // Only same-site paths (the drive's Details page).
        if (typeof m.href === 'string' && m.href.charAt(0) === '/' && m.href.charAt(1) !== '/') {
            const link = document.createElement('a');
            link.href = m.href;
            link.textContent = 'Details';
            node.appendChild(link);
        }
        return node;
    }

    function select(entry, opts) {
        if (!map) return;
        if (selected && selected !== entry) {
            selected.marker.setSelected(false);
            if (selected.card) selected.card.classList.remove('is-selected');
        }
        selected = entry;
        entry.marker.setSelected(true);
        if (entry.card) entry.card.classList.add('is-selected');
        if (opts.pan) map.setView(entry.data.lat, entry.data.lng, 15);
        map.openInfo(entry.marker, popupNode(entry.data));
        // From a pin on a wide screen, bring the matching card into view next to the map.
        if (opts.fromMap && entry.card && mapBesideList()) {
            entry.card.scrollIntoView({ behavior: scrollBehavior(), block: 'nearest' });
        }
    }

    function fail() {
        map = null;
        mapButtons().forEach((b) => { b.hidden = true; });
        D.mapUnavailable(mapEl, 'The map could not load. Everything is still in the list.');
    }

    // ----- map -----

    mapEl.replaceChildren();   // drop the no-JavaScript notice
    D.create(mapEl, { center: center, zoom: num(mapEl.dataset.defaultZoom) || 6, bounds: box, strictBounds: strictBounds })
        .then(function (adapter) {
            map = adapter;
            const points = [];
            data.forEach(function (m) {
                const entry = { data: m, card: cardOf(m.id), marker: null };
                entry.marker = map.addMarker({
                    lat: m.lat, lng: m.lng, kind: m.kind, text: PIN_TEXT[m.kind], title: m.label || '',
                    onClick: function () { select(entry, { fromMap: true }); }
                });
                entries.set(String(m.id), entry);
                points.push({ lat: m.lat, lng: m.lng });
            });
            if (points.length) map.fitTo(points, 15);
            mapButtons().forEach((b) => { b.hidden = !entries.has(b.dataset.showOnMap); });
        })
        .catch(function (e) {
            console.warn('Map failed to load', e);
            fail();
        });

    document.addEventListener('dugtong:maps-auth-failure', fail);

    document.addEventListener('click', function (e) {
        const btn = e.target.closest('[data-show-on-map]');
        if (!btn || !map) return;
        const entry = entries.get(btn.dataset.showOnMap);
        if (!entry) return;
        select(entry, { pan: true });
        // When the map sits below the list, bring it into view.
        if (!mapBesideList()) mapEl.scrollIntoView({ behavior: scrollBehavior(), block: 'center' });
    });

    // ----- "Use my location" (blood banks) -----

    if (!locateBtn || !list || !navigator.geolocation) return;
    locateBtn.hidden = false;

    function sortByDistance(me) {
        const items = Array.from(list.children).map(function (li) {
            const lat = num(li.dataset.lat);
            const lng = num(li.dataset.lng);
            const km = Number.isFinite(lat) && Number.isFinite(lng)
                ? D.haversineKm(me, { lat: lat, lng: lng })
                : Infinity;
            return { li: li, km: km };
        });
        items.sort((a, b) => a.km - b.km);
        items.forEach(function (it) {
            const badge = it.li.querySelector('[data-distance]');
            if (badge) {
                badge.hidden = it.km === Infinity;
                badge.textContent = it.km === Infinity ? '' : D.formatKm(it.km) + ' away';
            }
            list.appendChild(it.li);
        });
        return items;
    }

    function showMe(me, items) {
        if (!map) return;
        if (meMarker) meMarker.remove();
        meMarker = map.addMarker({ lat: me.lat, lng: me.lng, kind: 'me', title: 'You are here (approx.)' });
        const points = [me];
        items.slice(0, 3).forEach(function (it) {
            if (it.km !== Infinity) points.push({ lat: num(it.li.dataset.lat), lng: num(it.li.dataset.lng) });
        });
        map.fitTo(points, 14);
    }

    locateBtn.addEventListener('click', function () {
        locateBtn.disabled = true;
        setStatus('Finding your location…');
        navigator.geolocation.getCurrentPosition(function (pos) {
            locateBtn.disabled = false;
            const me = { lat: pos.coords.latitude, lng: pos.coords.longitude };
            if (!insideBox(me)) {
                setStatus('Your location looks outside ' + (mapEl.dataset.regionName || 'the Philippines') + ', so the list keeps its order.');
                return;
            }
            const items = sortByDistance(me);
            showMe(me, items);
            setStatus('Sorted pinned blood banks by distance from you (straight line). Banks without pins remain listed after them.');
        }, function (err) {
            locateBtn.disabled = false;
            const code = err && err.code;
            setStatus(code === 1
                ? 'Location permission was denied. The list keeps its order.'
                : code === 3
                    ? 'Finding your location took too long. Try again.'
                    : 'Your location is unavailable right now. Try again later.');
        }, { enableHighAccuracy: false, timeout: 10000, maximumAge: 60000 });
    });
})();
