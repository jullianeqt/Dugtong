// Shares the donor's location ONLY when the button is pressed (no background tracking, no watchPosition).
// The server re-checks that the point is inside Metro Manila; the check here only gives faster feedback.
(function () {
    const btn = document.getElementById('shareLocationBtn');
    const form = document.getElementById('shareLocationForm');
    const status = document.getElementById('locationStatus');
    if (!btn || !form) return;

    const originalLabel = btn.innerHTML;

    function show(message, tone) {
        if (!status) return;
        status.className = 'loc-status alert py-2 px-3 mb-0 ' + (tone === 'error' ? 'alert-warning' : 'alert-info');
        status.textContent = message;
        status.classList.remove('d-none');
    }

    function reset() {
        btn.disabled = false;
        btn.removeAttribute('aria-busy');
        btn.innerHTML = originalLabel;
    }

    function bound(name) {
        const v = parseFloat(form.dataset[name]);
        return isNaN(v) ? null : v;
    }

    function insideMetroManila(lat, lng) {
        const minLat = bound('minLat'), maxLat = bound('maxLat'), minLng = bound('minLng'), maxLng = bound('maxLng');
        if (minLat === null || maxLat === null || minLng === null || maxLng === null) return true; // let the server decide
        return lat >= minLat && lat <= maxLat && lng >= minLng && lng <= maxLng;
    }

    btn.addEventListener('click', function () {
        if (!navigator.geolocation) {
            show('Your browser cannot share a location. We will keep using your city for approximate distances.', 'error');
            return;
        }
        btn.disabled = true;
        btn.setAttribute('aria-busy', 'true');
        btn.textContent = 'Getting your location…';
        show('Waiting for your permission. Your browser will ask you to allow location.');

        navigator.geolocation.getCurrentPosition(
            function (pos) {
                const lat = pos.coords.latitude, lng = pos.coords.longitude;
                if (!insideMetroManila(lat, lng)) {
                    reset();
                    show('You seem to be outside Metro Manila. DUG+ONG covers Metro Manila only, so we will keep using your city.', 'error');
                    return;
                }
                form.querySelector('#Latitude').value = lat.toFixed(5);
                form.querySelector('#Longitude').value = lng.toFixed(5);
                show('Saving your location…');
                form.submit(); // POST with the antiforgery token rendered inside the form
            },
            function (err) {
                reset();
                const msg = err.code === 1
                    ? 'Location permission was denied. We will use your city for approximate distances. See "How to turn on location" below to try again.'
                    : err.code === 2
                        ? 'Your location is unavailable right now. Check that location services are on, then try again.'
                        : err.code === 3
                            ? 'Getting your location took too long. Please try again.'
                            : 'Could not get your location. Please try again.';
                show(msg, 'error');
            },
            { enableHighAccuracy: true, timeout: 10000, maximumAge: 60000 }
        );
    });
})();
