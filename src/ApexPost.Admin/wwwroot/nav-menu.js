// On a narrow screen the menu is opened by the checkbox .navbar-toggler; a click anywhere in the menu closes it again.
// This replaces the template's inline onclick, which the panel's content security policy does not run (SF-21).
document.addEventListener('click', event => {
    if (event.target instanceof Element && event.target.closest('.nav-scrollable')) {
        document.querySelector('.navbar-toggler')?.click();
    }
});
