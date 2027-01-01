// Apply the saved theme before React mounts to avoid a colour flash.
(function () {
  try {
    // Customer order pages are always light; ignore any saved staff theme.
    var path = window.location.pathname
    if (path === '/order' || path.indexOf('/order/') === 0) {
      document.documentElement.dataset.theme = 'fastbip-light'
      return
    }

    var stored = window.localStorage.getItem('fastbip-theme')
    if (stored === 'fastbip' || stored === 'fastbip-dark') {
      document.documentElement.dataset.theme = stored
    }
  } catch (error) {
    /* Storage can be unavailable; the CSS default theme still applies. */
  }
})()
