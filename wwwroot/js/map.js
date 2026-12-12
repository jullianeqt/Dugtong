// DugMap: one small map API over two providers (decision D-25).
//   * Google Maps JavaScript API (advanced markers) when the server configured Maps:GoogleApiKey.
//   * Leaflet + OpenStreetMap otherwise, so pin picking keeps working without a key.
// window.dugtongMaps is written by Views/Shared/_GoogleMapsLoader.cshtml.
//
// The #map element rendered by _Map.cshtml is initialised automatically:
//   picker mode (request form): click or drag one pin to fill #Latitude/#Longitude (5 decimals), warn when the
//     pin is outside Metro Manila (#map-warning), recentre on the chosen #City, and wire #use-my-location /
//     #clear-location with messages in #location-status. Other scripts can move the pin by dispatching
//     a "dug:set-pin" CustomEvent on #map with detail { lat, lng, zoom? }.
//   view mode: the hospital pin plus data-markers. Labels are set with textContent, never innerHTML.
// The server re-validates every coordinate it receives.
(function () {
    'use strict';

    const MANILA = { lat: 14.5995, lng: 120.9842 };
    const cfg = window.dugtongMaps || {};
    const bounds = cfg.bounds || { minLat: 14.34, maxLat: 14.79, minLng: 120.90, maxLng: 121.14 };
    const cities = Array.isArray(cfg.cities) ? cfg.cities : [];
    const provider = cfg.provider === 'google' ? 'google' : 'leaflet';

    // ----- geometry helpers -----

    function inside(lat, lng) {
        return lat >= bounds.minLat && lat <= bounds.maxLat && lng >= bounds.minLng && lng <= bounds.maxLng;
    }

    // Straight-line (Haversine) distance in km, the same formula as DistanceService.
    function haversineKm(a, b) {
        const R = 6371.0;
        const rad = (d) => d * Math.PI / 180;
        const dLat = rad(b.lat - a.lat), dLng = rad(b.lng - a.lng);
        const h = Math.sin(dLat / 2) ** 2 + Math.cos(rad(a.lat)) * Math.cos(rad(b.lat)) * Math.sin(dLng / 2) ** 2;
        return 2 * R * Math.asin(Math.sqrt(h));
    }

    function formatKm(km) {
        if (km < 0.5) return '< 0.5 km';
        return (km < 10 ? km.toFixed(1) : Math.round(km).toString()) + ' km';
    }

    // The Metro Manila city whose centroid is closest, or null when the point is outside the bounds.
    // Returns { id, lat, lng }: id is the MetroManilaCity enum value (the #City select's option value).
    function nearestCity(lat, lng) {
        if (!inside(lat, lng) || cities.length === 0) return null;
        let best = null, bestKm = Infinity;
        cities.forEach(function (c) {
            const km = haversineKm({ lat: lat, lng: lng }, c);
            if (km < bestKm) { best = c; bestKm = km; }
        });
        return best;
    }

    function cityById(value) {
        const v = String(value);
        return cities.find((c) => String(c.id) === v) || null;
    }

    // A .dug-pin element (styles in site.css). Text goes in with textContent.
    function pinElement(kind, text) {
        const pin = document.createElement('span');
        pin.className = 'dug-pin' + (kind ? ' is-' + kind : '');
        pin.textContent = text || '';
        pin.setAttribute('aria-hidden', 'true');
        return pin;
    }

    function defaultPinText(kind) {
        return kind === 'hospital' ? 'H' : kind === 'bloodbank' ? 'B' : kind === 'me' ? 'Me' : kind === 'donor' ? 'D' : kind === 'drive' ? 'D' : '';
    }

    // ----- Google provider -----

    let googleLibs = null;
    function loadGoogle() {
        if (provider !== 'google') return Promise.reject(new Error('Google Maps is not configured.'));
        if (!window.google || !google.maps || typeof google.maps.importLibrary !== 'function') {
            return Promise.reject(new Error('The Google Maps loader is missing.'));
        }
        if (!googleLibs) {
            googleLibs = Promise.all([
                google.maps.importLibrary('maps'),
                google.maps.importLibrary('marker'),
                google.maps.importLibrary('core')
            ]).then(function (libs) { return { maps: libs[0], marker: libs[1], core: libs[2] }; });
            googleLibs.catch(function () { googleLibs = null; });   // allow a retry after a network error
        }
        return googleLibs;
    }

    function loadPlaces() {
        return loadGoogle().then(function () { return google.maps.importLibrary('places'); });
    }

    const posOf = (p) => (p ? { lat: typeof p.lat === 'function' ? p.lat() : p.lat, lng: typeof p.lng === 'function' ? p.lng() : p.lng } : null);

    function createGoogle(el, center, zoom, opts) {
        return loadGoogle().then(function (libs) {
            const mapOptions = {
                center: center, zoom: zoom, mapId: cfg.mapId || 'DEMO_MAP_ID',
                clickableIcons: false, streetViewControl: false, mapTypeControl: false, fullscreenControl: true,
                gestureHandling: 'cooperative'
            };
            if (opts && opts.strictBounds && opts.bounds) {
                mapOptions.restriction = {
                    latLngBounds: {
                        north: opts.bounds.maxLat, south: opts.bounds.minLat,
                        east: opts.bounds.maxLng, west: opts.bounds.minLng
                    },
                    strictBounds: true
                };
            }
            const map = new libs.maps.Map(el, mapOptions);
            const info = new libs.maps.InfoWindow();

            return {
                provider: 'google',
                raw: map,
                setView: function (lat, lng, z) { map.setCenter({ lat: lat, lng: lng }); if (z) map.setZoom(z); },
                onClick: function (cb) {
                    map.addListener('click', function (e) { if (e && e.latLng) cb(e.latLng.lat(), e.latLng.lng()); });
                },
                addMarker: function (o) {
                    const content = pinElement(o.kind, o.text !== undefined ? o.text : defaultPinText(o.kind));
                    const m = new libs.marker.AdvancedMarkerElement({
                        map: map, position: { lat: o.lat, lng: o.lng }, title: o.title || '', content: content,
                        gmpDraggable: !!o.draggable
                    });
                    if (o.draggable && o.onDragEnd) {
                        m.addListener('dragend', function () { const p = posOf(m.position); if (p) o.onDragEnd(p.lat, p.lng); });
                    }
                    if (o.onClick) {
                        // "gmp-click" is the current event; "click" covers older weekly builds. Ignore a double fire.
                        let last = 0;
                        const fire = function () { const now = Date.now(); if (now - last < 300) return; last = now; o.onClick(); };
                        m.addEventListener('gmp-click', fire);
                        if (typeof m.addListener === 'function') m.addListener('click', fire);
                    }
                    return {
                        raw: m, element: content,
                        setPosition: function (lat, lng) { m.position = { lat: lat, lng: lng }; },
                        getPosition: function () { return posOf(m.position); },
                        setSelected: function (on) { content.classList.toggle('is-selected', !!on); m.zIndex = on ? 1000 : null; },
                        remove: function () { m.map = null; }
                    };
                },
                openInfo: function (marker, node) { info.setContent(node); info.open({ map: map, anchor: marker.raw }); },
                closeInfo: function () { info.close(); },
                fitTo: function (points, maxZoom) {
                    if (!points.length) return;
                    if (points.length === 1) { this.setView(points[0].lat, points[0].lng, maxZoom || 15); return; }
                    const b = new libs.core.LatLngBounds();
                    points.forEach(function (p) { b.extend(p); });
                    map.fitBounds(b, 40);
                    if (maxZoom) {
                        (libs.core.event || google.maps.event).addListenerOnce(map, 'idle', function () {
                            if (map.getZoom() > maxZoom) map.setZoom(maxZoom);
                        });
                    }
                }
            };
        });
    }

    // ----- Leaflet provider -----

    function createLeaflet(el, center, zoom, opts) {
        if (typeof L === 'undefined') return Promise.reject(new Error('Leaflet did not load.'));
        const b = opts && opts.bounds;
        const limit = b ? L.latLngBounds([b.minLat, b.minLng], [b.maxLat, b.maxLng]) : null;
        const map = (limit ? L.map(el, {
            maxBounds: limit,
            maxBoundsViscosity: 1.0,
            minZoom: opts.minZoom || 0,
            zoomSnap: opts.strictBounds ? 0.25 : 1
        }) : L.map(el))
            .setView([center.lat, center.lng], zoom);
        const tileOptions = {
            maxZoom: 19,
            attribution: '&copy; <a href="https://www.openstreetmap.org/copyright">OpenStreetMap</a> contributors'
        };
        if (limit) {
            // Farthest zoom-out = the box fits the map, so edge pins remain visible at every permitted zoom.
            const fitMinZoom = function () {
                const size = map.getSize();
                if (size.x && size.y) map.setMinZoom(Math.max(opts.minZoom || 0, map.getBoundsZoom(limit, false)));
            };
            fitMinZoom();
            map.on('resize', fitMinZoom);
            tileOptions.bounds = opts.strictBounds ? limit : limit.pad(2);
        }
        if (limit && opts.strictBounds) {
            tileOptions.noWrap = true;
            const pane = map.createPane('regional-mask');
            pane.style.zIndex = '350';
            pane.style.pointerEvents = 'none';
            const outer = [[-85, -180], [-85, 180], [85, 180], [85, -180]];
            const inner = [[b.minLat, b.minLng], [b.maxLat, b.minLng], [b.maxLat, b.maxLng], [b.minLat, b.maxLng]];
            L.polygon([outer, inner], {
                pane: 'regional-mask', stroke: false, fillColor: 'var(--paper-2)', fillOpacity: 1, interactive: false
            }).addTo(map);
        }
        L.tileLayer(cfg.tileUrl || el.dataset.tileUrl || 'https://tile.openstreetmap.org/{z}/{x}/{y}.png', tileOptions).addTo(map);

        return Promise.resolve({
            provider: 'leaflet',
            raw: map,
            setView: function (lat, lng, z) { map.setView([lat, lng], z || map.getZoom()); },
            onClick: function (cb) { map.on('click', function (e) { cb(e.latlng.lat, e.latlng.lng); }); },
            addMarker: function (o) {
                const content = pinElement(o.kind, o.text !== undefined ? o.text : defaultPinText(o.kind));
                const size = (o.kind === 'hospital' || o.kind === 'bloodbank') ? 34 : 30;
                const icon = L.divIcon({ className: 'dug-pin-wrap', html: content, iconSize: [size, size], iconAnchor: [size / 2, size / 2], popupAnchor: [0, -size / 2] });
                const m = L.marker([o.lat, o.lng], { icon: icon, draggable: !!o.draggable, title: o.title || '', keyboard: true }).addTo(map);
                if (o.draggable && o.onDragEnd) {
                    m.on('dragend', function () { const p = m.getLatLng(); o.onDragEnd(p.lat, p.lng); });
                }
                if (o.onClick) m.on('click', function () { o.onClick(); });
                return {
                    raw: m, element: content,
                    setPosition: function (lat, lng) { m.setLatLng([lat, lng]); },
                    getPosition: function () { const p = m.getLatLng(); return { lat: p.lat, lng: p.lng }; },
                    setSelected: function (on) { content.classList.toggle('is-selected', !!on); m.setZIndexOffset(on ? 1000 : 0); },
                    remove: function () { map.removeLayer(m); }
                };
            },
            openInfo: function (marker, node) { marker.raw.unbindPopup(); marker.raw.bindPopup(node).openPopup(); },
            closeInfo: function () { map.closePopup(); },
            fitTo: function (points, maxZoom) {
                if (!points.length) return;
                if (points.length === 1) { this.setView(points[0].lat, points[0].lng, maxZoom || 15); return; }
                map.fitBounds(points.map((p) => [p.lat, p.lng]), { padding: [30, 30], maxZoom: maxZoom || 15 });
            }
        });
    }

    // Maps can be created inside a hidden step (e.g. a multi-step form) and shown later; the page then fires a
    // window "resize". On resize: Leaflet re-measures (invalidateSize) and Google keeps its centre. If the map
    // was hidden (zero size) when the last view was set, that view is applied again once it is visible.
    function watchResize(el, adapter) {
        const hidden = () => el.clientWidth === 0 || el.clientHeight === 0;
        let last = null;            // { kind: 'view', args } or { kind: 'fit', args }
        let staleView = hidden();   // the last view was applied while hidden
        const setView = adapter.setView, fitTo = adapter.fitTo;
        adapter.setView = function () { last = { kind: 'view', args: arguments }; staleView = hidden(); return setView.apply(adapter, arguments); };
        adapter.fitTo = function () { last = { kind: 'fit', args: arguments }; staleView = hidden(); return fitTo.apply(adapter, arguments); };

        let frame = 0;
        window.addEventListener('resize', function () {
            if (frame) return;
            frame = requestAnimationFrame(function () {
                frame = 0;
                if (hidden()) return;
                if (adapter.provider === 'leaflet') adapter.raw.invalidateSize();
                if (staleView && last) {
                    (last.kind === 'fit' ? fitTo : setView).apply(adapter, last.args);
                    staleView = false;
                } else if (adapter.provider === 'google') {
                    const c = adapter.raw.getCenter();
                    if (c) adapter.raw.setCenter(c);
                }
            });
        });
        return adapter;
    }

    // create(el, { center, zoom, bounds?, minZoom?, strictBounds? }) -> Promise<adapter>
    //   bounds limits Leaflet navigation/tiles; strictBounds additionally masks outside it and enables Google's
    //   native strict restriction. Bounds are the configured regional rectangle, not administrative borders.
    function create(el, opts) {
        opts = opts || {};
        const center = opts.center || MANILA;
        const zoom = opts.zoom || 11;
        return (provider === 'google' ? createGoogle(el, center, zoom, opts) : createLeaflet(el, center, zoom, opts))
            .then(function (adapter) {
                watchResize(el, adapter);
                // Remember the initial view so a map created while hidden is centred when it appears.
                adapter.setView(center.lat, center.lng, zoom);
                return adapter;
            });
    }

    function mapUnavailable(el, message) {
        const p = document.createElement('p');
        p.className = 'p-3 m-0 small';
        p.textContent = message;
        el.replaceChildren(p);
    }

    window.DugMap = {
        provider: provider,
        config: cfg,
        bounds: bounds,
        cities: cities,
        inside: inside,
        haversineKm: haversineKm,
        formatKm: formatKm,
        nearestCity: nearestCity,
        cityById: cityById,
        pinElement: pinElement,
        create: create,
        loadGoogle: loadGoogle,
        loadPlaces: loadPlaces,
        mapUnavailable: mapUnavailable
    };

    // ----- _Map.cshtml: the page's #map -----

    function initPageMap() {
        const el = document.getElementById('map');
        if (!el || el.dataset.dugMap) return;
        el.dataset.dugMap = '1';

        const num = (v) => (v === undefined || v === '' ? null : parseFloat(v));
        const picker = (el.dataset.mode || 'picker') === 'picker';
        const latInput = document.getElementById('Latitude');
        const lngInput = document.getElementById('Longitude');
        const citySelect = document.getElementById('City');
        const warning = document.getElementById('map-warning');
        const status = document.getElementById('location-status');

        let lat = num(el.dataset.lat), lng = num(el.dataset.lng);
        if (picker && latInput && lngInput && latInput.value && lngInput.value) {
            lat = parseFloat(latInput.value);
            lng = parseFloat(lngInput.value);
        }
        const hasPin = lat !== null && lng !== null && !isNaN(lat) && !isNaN(lng);

        let map = null;      // adapter, null until loaded (or if the map failed)
        let marker = null;
        let pending = hasPin ? { lat: lat, lng: lng } : null;   // pin to draw once the map is ready
        let pendingCenter = null;
        let viewPinEnabled = hasPin;
        let viewBankCleared = false;

        function setStatus(text) { if (status) status.textContent = text; }

        function write(newLat, newLng) {
            if (latInput) latInput.value = newLat.toFixed(5);
            if (lngInput) lngInput.value = newLng.toFixed(5);
            if (warning) warning.hidden = inside(newLat, newLng);
        }

        function drawPin(newLat, newLng) {
            if (!map) { pending = { lat: newLat, lng: newLng }; return; }
            if (marker) { marker.setPosition(newLat, newLng); return; }
            marker = map.addMarker({
                lat: newLat, lng: newLng, kind: 'hospital', title: 'Hospital location', draggable: true,
                onDragEnd: write
            });
        }

        function place(newLat, newLng) { drawPin(newLat, newLng); write(newLat, newLng); }

        function centerOnBloodBank(detail) {
            if (!detail || typeof detail.lat !== 'number' || typeof detail.lng !== 'number') return;
            viewBankCleared = false;
            if (!map) { pendingCenter = detail; return; }
            if (marker) marker.remove();
            const label = document.createElement('span');
            label.textContent = detail.title || 'Selected blood bank';
            marker = map.addMarker({
                lat: detail.lat, lng: detail.lng, kind: 'hospital', title: label.textContent, draggable: false,
                onClick: function () { map.openInfo(marker, label); }
            });
            map.setView(detail.lat, detail.lng, detail.zoom || 15);
            pendingCenter = null;
        }

        el.addEventListener('dug:center-on-bank', function (e) { centerOnBloodBank(e.detail); });
        el.addEventListener('dug:clear-bank', function () {
            pendingCenter = null;
            viewPinEnabled = false;
            viewBankCleared = true;
            if (marker) { marker.remove(); marker = null; }
            if (map) map.setView(MANILA.lat, MANILA.lng, 11);
        });

        function clearPin() {
            if (marker) { marker.remove(); marker = null; }
            pending = null;
            if (latInput) latInput.value = '';
            if (lngInput) lngInput.value = '';
            if (warning) warning.hidden = true;
        }

        const regionalBounds = ['minLat', 'maxLat', 'minLng', 'maxLng'].every(function (key) {
            return el.dataset[key] !== undefined && el.dataset[key] !== '' && !isNaN(parseFloat(el.dataset[key]));
        }) ? {
            minLat: parseFloat(el.dataset.minLat), maxLat: parseFloat(el.dataset.maxLat),
            minLng: parseFloat(el.dataset.minLng), maxLng: parseFloat(el.dataset.maxLng)
        } : bounds;
        const ready = create(el, {
            center: hasPin ? { lat: lat, lng: lng } : MANILA, zoom: hasPin ? 15 : 11,
            bounds: regionalBounds, strictBounds: el.dataset.strictBounds === 'true'
        })
            .then(function (adapter) {
                map = adapter;
                if (!picker) {
                    drawViewMarkers();
                    if (viewBankCleared) map.setView(MANILA.lat, MANILA.lng, 11);
                    return map;
                }
                if (pending) {
                    drawPin(pending.lat, pending.lng);
                    if (warning) warning.hidden = inside(pending.lat, pending.lng);
                }
                map.onClick(place);
                return map;
            })
            .catch(function () {
                mapUnavailable(el, picker
                    ? 'The map could not load. You can still use your current location, or leave it to use the city center (approx.).'
                    : 'The map could not load. Check your internet connection and refresh the page.');
                return null;
            });
        el.dugMapReady = ready;

        document.addEventListener('dugtong:maps-auth-failure', function () {
            mapUnavailable(el, 'Google Maps rejected this site\'s API key, so the map is unavailable. Please tell an administrator.');
        });

        function drawViewMarkers() {
            const points = [];
            if (hasPin && viewPinEnabled) {
                const label = document.createElement('span');
                label.textContent = 'Hospital';
                marker = map.addMarker({ lat: lat, lng: lng, kind: 'hospital', title: 'Hospital', draggable: false, onClick: function () { map.openInfo(marker, label); } });
                points.push({ lat: lat, lng: lng });
            }
            // Extra pins (accepted donors, hospitals on the donor list, blood banks, blood drives). The server only
            // renders data-markers for viewers allowed to see them.
            let extra = [];
            try { extra = JSON.parse(el.dataset.markers || '[]'); } catch (e) { extra = []; }
            if (!Array.isArray(extra)) extra = [];
            extra.forEach(function (m) {
                if (!m || typeof m.lat !== 'number' || typeof m.lng !== 'number') return;
                const kind = m.kind === 'donor' || m.kind === 'bloodbank' || m.kind === 'drive' ? m.kind : 'hospital';
                let content;
                if (typeof m.href === 'string' && m.href) {
                    content = document.createElement('a');
                    content.href = m.href;
                } else {
                    content = document.createElement('span');
                }
                content.textContent = m.label || '';   // textContent: never inject markup from data
                const mk = map.addMarker({ lat: m.lat, lng: m.lng, kind: kind, title: m.label || '', onClick: function () { map.openInfo(mk, content); } });
                points.push({ lat: m.lat, lng: m.lng });
            });
            if (points.length > 1) map.fitTo(points, 15);
            else if (points.length === 1 && !hasPin) map.setView(points[0].lat, points[0].lng, 15);
            if (pendingCenter) centerOnBloodBank(pendingCenter);
        }


        if (!picker) return;

        // Other scripts (the hospital search) move the pin this way.
        el.addEventListener('dug:set-pin', function (e) {
            const d = e.detail || {};
            if (typeof d.lat !== 'number' || typeof d.lng !== 'number') return;
            place(d.lat, d.lng);
            if (map) map.setView(d.lat, d.lng, d.zoom || 16);
        });

        // With no pin yet, picking a city recentres the map on its centroid (the pin stays unset).
        if (citySelect) {
            citySelect.addEventListener('change', function () {
                const c = cityById(citySelect.value);
                if (c && !marker && map) map.setView(c.lat, c.lng, 13);
            });
        }

        const useBtn = document.getElementById('use-my-location');
        if (useBtn) {
            useBtn.addEventListener('click', function () {
                if (!navigator.geolocation) { setStatus('Location is not supported by this browser.'); return; }
                setStatus('Locating...');
                navigator.geolocation.getCurrentPosition(function (pos) {
                    const la = pos.coords.latitude, ln = pos.coords.longitude;
                    place(la, ln);
                    if (map) map.setView(la, ln, 15);
                    setStatus(inside(la, ln)
                        ? 'Location set. You can still move the pin before posting.'
                        : 'Your location is outside Metro Manila. Please move the pin.');
                }, function () {
                    setStatus('Could not get your location. Click the map to drop a pin, or leave it to use the city center.');
                }, { enableHighAccuracy: true, timeout: 10000, maximumAge: 60000 });
            });
        }

        const clearBtn = document.getElementById('clear-location');
        if (clearBtn) {
            clearBtn.addEventListener('click', function () {
                clearPin();
                setStatus('Pin cleared. The city center (approx.) will be used.');
            });
        }
    }

    if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', initPageMap);
    else initPageMap();
})();
