// Leaflet map helper. Picker mode (request form): click to place one pin and fill the hidden
// Latitude/Longitude fields. View mode: show a single marker. The server re-checks the bounds.
(function () {
    'use strict';

    const el = document.getElementById('map');
    if (!el || typeof L === 'undefined') return;

    const num = (v) => (v === undefined || v === '' ? null : parseFloat(v));
    const bounds = {
        minLat: parseFloat(el.dataset.minLat), maxLat: parseFloat(el.dataset.maxLat),
        minLng: parseFloat(el.dataset.minLng), maxLng: parseFloat(el.dataset.maxLng)
    };
    const inside = (lat, lng) =>
        lat >= bounds.minLat && lat <= bounds.maxLat && lng >= bounds.minLng && lng <= bounds.maxLng;

    const picker = (el.dataset.mode || 'picker') === 'picker';
    const latInput = document.getElementById('Latitude');
    const lngInput = document.getElementById('Longitude');
    const citySelect = document.getElementById('City');
    const warning = document.getElementById('map-warning');
    const status = document.getElementById('location-status');
    const centroids = window.dugtongCityCentroids || {};

    let lat = num(el.dataset.lat), lng = num(el.dataset.lng);
    if (picker && latInput && lngInput && latInput.value && lngInput.value) {
        lat = parseFloat(latInput.value);
        lng = parseFloat(lngInput.value);
    }

    const hasPin = lat !== null && lng !== null && !isNaN(lat) && !isNaN(lng);
    const map = L.map(el).setView(hasPin ? [lat, lng] : [14.5995, 120.9842], hasPin ? 15 : 11);
    L.tileLayer(el.dataset.tileUrl, {
        maxZoom: 19,
        attribution: '&copy; <a href="https://www.openstreetmap.org/copyright">OpenStreetMap</a> contributors'
    }).addTo(map);

    let marker = null;

    function setStatus(text) { if (status) status.textContent = text; }

    function place(newLat, newLng) {
        const latLng = [newLat, newLng];
        if (marker) { marker.setLatLng(latLng); }
        else {
            marker = L.marker(latLng, { draggable: true }).addTo(map);
            marker.on('dragend', function () {
                const p = marker.getLatLng();
                write(p.lat, p.lng);
            });
        }
        write(newLat, newLng);
    }

    function write(newLat, newLng) {
        if (latInput) latInput.value = newLat.toFixed(5);
        if (lngInput) lngInput.value = newLng.toFixed(5);
        if (warning) warning.hidden = inside(newLat, newLng);
    }

    function clearPin() {
        if (marker) { map.removeLayer(marker); marker = null; }
        if (latInput) latInput.value = '';
        if (lngInput) lngInput.value = '';
        if (warning) warning.hidden = true;
    }

    if (!picker) {
        if (hasPin) L.marker([lat, lng]).addTo(map);
        return;
    }

    if (hasPin) {
        marker = L.marker([lat, lng], { draggable: true }).addTo(map);
        marker.on('dragend', function () { const p = marker.getLatLng(); write(p.lat, p.lng); });
        if (warning) warning.hidden = inside(lat, lng);
    }

    map.on('click', function (e) { place(e.latlng.lat, e.latlng.lng); });

    // With no pin yet, picking a city recentres the map on its centroid (the pin stays unset).
    if (citySelect) {
        citySelect.addEventListener('change', function () {
            const c = centroids[citySelect.value];
            if (c && !marker) map.setView(c, 13);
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
                map.setView([la, ln], 15);
                setStatus(inside(la, ln)
                    ? 'Location set. You can still move the pin before posting.'
                    : 'Your location is outside Metro Manila. Please move the pin.');
            }, function () {
                setStatus('Could not get your location. Click the map to drop a pin, or leave it to use the city center.');
            });
        });
    }

    const clearBtn = document.getElementById('clear-location');
    if (clearBtn) {
        clearBtn.addEventListener('click', function () {
            clearPin();
            setStatus('Pin cleared. The city center (approx.) will be used.');
        });
    }
})();
