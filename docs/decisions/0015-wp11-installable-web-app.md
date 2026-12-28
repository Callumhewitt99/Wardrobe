# ADR 0015 — Browser installation for Threadkeep

Status: Accepted by owner

Date: 2026-12-28

The owner accepted WP-10 and authorized WP-11. The first P2 slice is browser installation under WR-11. It uses the existing private HTTPS origin so it can reuse the responsive layout, authentication and data APIs without a separate client or dependency.

Use a web app manifest with a stable origin-relative identity, a root start URL, standalone display and original Threadkeep icons. Include an inset maskable icon and an Apple Touch icon. The published API host serves only the named manifest and icon files in addition to its existing static asset types. Guide installation from More and rely on browser-controlled install actions. [Install guide](../install-web-app.md)

The installed app connects to its host for sign-in and private data. Keep private responses out of persistent browser storage. Browser installation needs no service worker for this slice. Live install and launch on the owner’s Windows PC and iPhone remain pending. [Browser install requirements](https://developer.mozilla.org/en-US/docs/Web/Progressive_web_apps/Guides/Making_PWAs_installable)

Other P2 features require separate scope decisions under WP-11. WR-12 generative media and virtual try-on require their own data-handling and consent review.
