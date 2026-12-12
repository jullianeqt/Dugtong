// Search and select an admin-listed Metro Manila blood bank for a blood request.
(function () {
    'use strict';

    function init() {
        const picker = document.getElementById('blood-bank-picker');
        const hospital = document.getElementById('Hospital');
        if (!picker || !hospital || picker.dataset.ready) return;
        picker.dataset.ready = '1';

        const bankId = document.getElementById('BloodBankId');
        const citySelect = document.getElementById('City');
        const cityValue = document.getElementById('CityValue');
        const latitude = document.getElementById('Latitude');
        const longitude = document.getElementById('Longitude');
        const results = document.getElementById('blood-bank-results');
        const status = document.getElementById('blood-bank-status');
        const locationStatus = document.getElementById('location-status');
        let selectedName = bankId.value ? hospital.value.trim() : '';
        let timer = 0;
        let requestId = 0;

        function say(text) { status.textContent = text; }
        function setResultsVisible(visible) {
            results.hidden = !visible;
            hospital.setAttribute('aria-expanded', visible ? 'true' : 'false');
        }
        function clearResults() {
            results.replaceChildren();
            setResultsVisible(false);
        }
        function centerBank(lat, lng, title, zoom) {
            const mapEl = document.getElementById('map');
            if (!mapEl) return;
            const dispatch = function () {
                mapEl.dispatchEvent(new CustomEvent('dug:center-on-bank', {
                    detail: { lat: lat, lng: lng, title: title, zoom: zoom }
                }));
            };
            if (!mapEl.dugMapReady) window.setTimeout(dispatch, 0);
            else dispatch();
        }
        function cityCenter() {
            const city = window.DugMap && window.DugMap.cityById(citySelect.value);
            if (city) centerBank(city.lat, city.lng, selectedName + ' (approximate city center)', 13);
        }
        function showSelection(bank) {
            bankId.value = String(bank.id);
            selectedName = bank.name;
            hospital.value = bank.name;
            citySelect.value = String(bank.cityValue);
            cityValue.value = String(bank.cityValue);
            const hasCoordinates = bank.latitude !== null && bank.longitude !== null &&
                Number.isFinite(Number(bank.latitude)) && Number.isFinite(Number(bank.longitude));
            if (hasCoordinates) {
                const lat = Number(bank.latitude), lng = Number(bank.longitude);
                latitude.value = lat.toFixed(5);
                longitude.value = lng.toFixed(5);
                centerBank(lat, lng, bank.name, 16);
                locationStatus.textContent = 'Map centered on ' + bank.name + '.';
            } else {
                latitude.value = '';
                longitude.value = '';
                cityCenter();
                locationStatus.textContent = 'No map pin is listed for this blood bank. Showing the approximate city center.';
            }
            clearResults();
            const bankMessage = document.querySelector('[data-valmsg-for="BloodBankId"]');
            if (bankMessage) bankMessage.textContent = '';
            say('Selected ' + bank.name + ' · ' + bank.city + '.');
        }
        function render(matches, query, id) {
            if (id !== requestId) return;
            clearResults();
            if (!matches.length) {
                say('No available blood banks match “' + query + '”. Try another name.');
                return;
            }
            matches.forEach(function (bank, index) {
                const option = document.createElement('button');
                option.type = 'button';
                option.className = 'list-group-item list-group-item-action';
                option.id = 'blood-bank-option-' + index;
                option.setAttribute('role', 'option');
                const name = document.createElement('strong');
                name.className = 'd-block';
                name.textContent = bank.name;
                const details = document.createElement('span');
                details.className = 'small text-muted';
                details.textContent = [bank.address, bank.city].filter(Boolean).join(' · ');
                option.append(name, details);
                option.addEventListener('click', function () { showSelection(bank); });
                results.appendChild(option);
            });
            setResultsVisible(true);
            say(matches.length + (matches.length === 1 ? ' available blood bank. Select it.' : ' available blood banks. Select one.'));
        }
        async function search(query) {
            const q = query.trim();
            const id = ++requestId;
            clearResults();
            if (q.length < 2) {
                say('Type at least 2 letters to search available blood banks.');
                return;
            }
            say('Searching available blood banks…');
            try {
                const url = new URL(picker.dataset.searchUrl, window.location.origin);
                url.searchParams.set('q', q);
                const response = await fetch(url, { headers: { Accept: 'application/json' } });
                if (!response.ok) throw new Error('request failed');
                render(await response.json(), q, id);
            } catch (_) {
                if (id === requestId) say('Could not load the blood bank list. Check your connection and try again.');
            }
        }

        hospital.addEventListener('input', function () {
            const query = hospital.value.trim();
            if (bankId.value && query !== selectedName) {
                bankId.value = '';
                selectedName = '';
                citySelect.value = '';
                cityValue.value = '';
                latitude.value = '';
                longitude.value = '';
                locationStatus.textContent = 'Choose a blood bank from the suggestions to set its location.';
                const mapEl = document.getElementById('map');
                if (mapEl) mapEl.dispatchEvent(new CustomEvent('dug:clear-bank'));
            }
            window.clearTimeout(timer);
            timer = window.setTimeout(function () { search(query); }, 250);
        });
        hospital.addEventListener('focus', function () {
            if (!bankId.value && hospital.value.trim().length >= 2) search(hospital.value);
        });
        hospital.addEventListener('keydown', function (event) {
            if (event.key === 'Escape') clearResults();
            if (event.key === 'ArrowDown' && !results.hidden) {
                const first = results.querySelector('button');
                if (first) { event.preventDefault(); first.focus(); }
            }
        });
        results.addEventListener('keydown', function (event) {
            const options = Array.from(results.querySelectorAll('button'));
            const index = options.indexOf(document.activeElement);
            if (event.key === 'ArrowDown' && index < options.length - 1) {
                event.preventDefault(); options[index + 1].focus();
            } else if (event.key === 'ArrowUp') {
                event.preventDefault();
                if (index > 0) options[index - 1].focus();
                else hospital.focus();
            } else if (event.key === 'Escape') {
                clearResults(); hospital.focus();
            }
        });
        document.addEventListener('click', function (event) {
            if (!picker.contains(event.target)) clearResults();
        });

        if (bankId.value && selectedName) {
            citySelect.value = cityValue.value;
            const lat = latitude.value && Number(latitude.value);
            const lng = longitude.value && Number(longitude.value);
            if (lat && lng) centerBank(lat, lng, selectedName, 16);
            else cityCenter();
            say('Selected ' + selectedName + '. Type to search for a different blood bank.');
        } else {
            say('Type a blood bank name and choose one of the available options.');
        }
    }

    if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', init);
    else init();
})();
