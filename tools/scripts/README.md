# Operational commands

Owner-run restore/build/start commands and interactive owner setup/reset are documented in the root README. Owner commands run inside Wardrobe.Api, not shell scripts, and do not start an HTTP listener. Configure DATA_ROOT in the shell, then use --no-build --no-restore and --no-launch-profile when invoking the compiled command.

Seed, backup, restore, and schema-upgrade tools remain later work. No test scripts, destructive reset scripts, credential argument handlers, or personal-data fixtures are provided.
