const showcase = document.querySelector('[data-ambulance-showcase]');

if (showcase) {
    const load = () => import('./ambulance/viewer.js')
        .then(({ mountAmbulance }) => mountAmbulance(showcase))
        .catch(() => { showcase.hidden = true; });

    if ('IntersectionObserver' in window) {
        const observer = new IntersectionObserver(entries => {
            if (!entries.some(entry => entry.isIntersecting)) return;
            observer.disconnect();
            load();
        }, { rootMargin: '120px' });
        observer.observe(showcase.querySelector('.ambulance-stage'));
    } else {
        load();
    }
}
