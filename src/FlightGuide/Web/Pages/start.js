// Starts Blazor together with Fluent. A website does this by itself; here the files of the page are inside the exe.
import * as fluent from '/_content/Microsoft.FluentUI.AspNetCore.Components/Microsoft.FluentUI.AspNetCore.Components.lib.module.js';

// FlightGuide's window gives its title bar the same theme. In an ordinary browser there is no such window.
// The browser's own parts, such as scrollbars, follow it too.
document.body.addEventListener('themeChanged', change => {
  document.documentElement.style.colorScheme = change.detail.isDark ? 'dark' : 'light';
  window.chrome?.webview?.postMessage(change.detail.isDark);
});

fluent.beforeWebStart();
await Blazor.start();
fluent.afterWebStarted(Blazor);
