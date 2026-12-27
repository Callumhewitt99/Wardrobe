# Local development and deployment boundary

WP-00 is a local development scaffold, not a production deployment. See README for owner-run restore, build, and startup commands. Both API and Angular preview defaults bind to loopback only. No reverse proxy, firewall change, router port, public URL, container deployment, or remote service is configured.

A public Git repository does not make the running app suitable for public access. Do not use personal photos or runtime data in this preview. DATA_ROOT will hold private SQLite/assets/jobs in later packages and must remain outside web roots with appropriate host permissions. WP-00 only validates the setting and does not create or serve it.

Phone access requires the later authentication package plus owner-approved trusted LAN HTTPS. Do not turn off certificate validation or use a public development tunnel. LAN enablement and arbitrary Kestrel endpoint configuration are deliberately rejected in this scaffold.

Backup/restore and local owner setup/reset commands do not exist yet. Durable storage begins in WP-01/WP-02; consistent SQLite plus asset snapshots, restore validation, Windows hosting, and actual-device HTTPS/camera acceptance belong to WP-09. Do not copy a live database or imply these capabilities have been verified.
