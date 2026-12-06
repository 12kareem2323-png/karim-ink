(() => {
  "use strict";
  const root = document.documentElement;
  const button = document.getElementById("appearance");
  if (!button) return;
  const system = window.matchMedia("(prefers-color-scheme: dark)");
  const key = "velin-site-appearance";
  let preference;
  try {
    preference = localStorage.getItem(key);
  } catch (_) {
    /* Storage can be disabled. */
  }
  function render() {
    const dark =
      preference === "dark" || (preference !== "light" && system.matches);
    root.dataset.theme = dark ? "dark" : "light";
    button.textContent = dark ? "Light appearance" : "Dark appearance";
    button.setAttribute(
      "aria-label",
      `Switch to ${dark ? "light" : "dark"} appearance`,
    );
  }
  button.addEventListener("click", () => {
    preference = root.dataset.theme === "dark" ? "light" : "dark";
    try {
      localStorage.setItem(key, preference);
    } catch (_) {
      /* The current page still updates. */
    }
    render();
  });
  system.addEventListener("change", render);
  render();
  button.hidden = false;
})();
