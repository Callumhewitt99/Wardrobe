# Security

Threadkeep is an unfinished, local-only application scaffold. Authentication, storage, and release hardening are not complete. Do not host this preview publicly or put personal wardrobe data into it.

A public source repository is separate from a publicly accessible application. Runtime credentials, photos, databases, locations, logs, backups, and generated personal imagery must stay outside version control. The ignore rules are a convenience, not a security boundary. Review staged changes before publishing.

Report a suspected vulnerability through the repository's private vulnerability reporting feature if the owner enables it. Do not put credentials, personal data, or an exploitable private deployment address into a public issue. For a leaked credential, revoke it immediately; removing a file from the latest commit does not remove it from history.

The scaffold contains no live provider adapters, registration endpoint, default password, analytics, or remote assets. Production defaults use disabled AI/background processing and manual weather. CI has read-only repository permissions and does not receive provider credentials.
