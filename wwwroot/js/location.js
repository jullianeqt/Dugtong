// Shares the donor's location ONLY when the button is pressed (no background tracking, no watchPosition).
(function () {
    const btn = document.getElementById('shareLocationBtn');
    const form = document.getElementById('shareLocationForm');
    const status = document.getElementById('locationStatus');
    if (!btn || !form) return;

    function show(message) {
        if (status) { status.textContent = message; status.classList.remove('d-none'); }
    }

    btn.addEventListener('click', function () {
        if (!navigator.geolocation) {
            show('Location is not supported by this browser.');
            return;
        }
        btn.disabled = true;
        show('Waiting for your permission...');
        navigator.geolocation.getCurrentPosition(
            function (pos) {
                form.querySelector('#Latitude').value = pos.coords.latitude.toFixed(5);
                form.querySelector('#Longitude').value = pos.coords.longitude.toFixed(5);
                form.submit(); // POST with the antiforgery token rendered inside the form
            },
            function (err) {
                btn.disabled = false;
                const msg = err.code === 1
                    ? 'Location permission was denied. Your city will be used instead.'
                    : err.code === 3
                        ? 'Getting your location took too long. Please try again.'
                        : 'Could not get your location. Please try again.';
                show(msg);
            },
            { enableHighAccuracy: true, timeout: 10000, maximumAge: 60000 }
        );
    });
})();
