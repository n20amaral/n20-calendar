// Swipe left or right on a phone to see the next or previous week (two weeks on the public page).
// It only follows the ‹ and › links (rel="next" / rel="prev"), so without this script the buttons do the same.
(() => {
    const area = document.querySelector("main");
    const prev = document.querySelector('a[rel="prev"]');
    const next = document.querySelector('a[rel="next"]');
    if (!area || !prev || !next) return;

    let startX = null, startY = 0, dx = 0, horizontal = null;

    const reset = () => {
        startX = null;
        area.style.transition = "transform .2s ease-out, opacity .2s ease-out";
        area.style.transform = "";
        area.style.opacity = "";
    };

    area.addEventListener("touchstart", e => {
        if (e.touches.length !== 1) { startX = null; return; }
        startX = e.touches[0].clientX;
        startY = e.touches[0].clientY;
        dx = 0;
        horizontal = null;
        area.style.transition = "none";
    }, { passive: true });

    area.addEventListener("touchmove", e => {
        if (startX === null) return;
        dx = e.touches[0].clientX - startX;
        const dy = e.touches[0].clientY - startY;
        // Decide once per gesture: mostly sideways is a swipe, anything else is a normal scroll.
        if (horizontal === null && (Math.abs(dx) > 10 || Math.abs(dy) > 10))
            horizontal = Math.abs(dx) > Math.abs(dy) * 1.5;
        if (horizontal) area.style.transform = `translateX(${dx * 0.5}px)`;
    }, { passive: true });

    area.addEventListener("touchend", () => {
        if (startX === null) return;
        const far = Math.abs(dx) > Math.max(60, window.innerWidth * 0.18);
        if (horizontal && far) {
            startX = null;
            area.style.transition = "transform .15s ease-in, opacity .15s ease-in";
            area.style.transform = `translateX(${dx < 0 ? -30 : 30}%)`;
            area.style.opacity = "0";
            window.location.assign((dx < 0 ? next : prev).href);
        } else {
            reset();
        }
    });

    area.addEventListener("touchcancel", reset);
    // Coming back with the Back button restores the page from cache, still slid away.
    window.addEventListener("pageshow", reset);
})();
