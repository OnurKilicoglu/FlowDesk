try {
  var stored = localStorage.getItem('flowdesk.theme')
  var dark = stored ? stored === 'dark' : matchMedia('(prefers-color-scheme: dark)').matches
  document.documentElement.classList.toggle('dark', dark)
} catch (e) {
  /* storage unavailable: light theme */
}
