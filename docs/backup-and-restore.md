# Back up and recover Threadkeep

Run these commands from a private host console after building the API. Use the same OS account as the application. Keep an offline copy under an owner-only directory outside the repository, web roots, and live data root. The examples use relative folder names under a dedicated private working directory. The target directory must be new and its parent must already exist.

## Create a backup

Stop the app, scheduled task, job worker, and any other process using the data root. Prevent automatic restarts during the operation. Set WARDROBE_DATA_ROOT to the live directory and leave it set through the restore command if rehearsing a recovery.

```powershell
dotnet /path/to/published/Wardrobe.Api.dll data backup ./backups/wardrobe-copy
```

From the repository after building, the equivalent command is:

```powershell
dotnet run --project src/Wardrobe.Api --no-build --no-restore --no-launch-profile -- data backup ./backups/wardrobe-copy
```

The app, local owner commands, and backup use one file lock for each data root. Older app versions and external SQLite tools may be unaware of that lock. The command uses the SQLite backup API, strips sessions and password verifiers from the staged copy, and checks stored image sizes and SHA-256 hashes as it copies referenced images. It writes the new directory after the copy and manifest are complete. The live database keeps its existing credentials and data. [SQLite backup API](https://learn.microsoft.com/dotnet/standard/data/sqlite/backup)

Keep the complete directory together. It contains wardrobe.db, objects/, and the hidden .threadkeep-backup.json manifest. The manifest records its format version, creation time, schema fingerprint, and checksums. The snapshot includes wardrobe data, saved outfits and wear history, trip plans, and job records. It omits unreferenced objects, raw upload staging, Data Protection keys, session rows, and password verifiers. Images and metadata are still private user data. The command uses filesystem permissions for privacy. Use your own encrypted storage when moving or retaining copies.

## Restore to a new location

Restore a backup you trust. Checksums detect corruption and inconsistencies between files. Keep the backup under your control because the manifest has no signature. Leave the old data root available for rollback and point the restore command at a separate new directory.

```powershell
dotnet /path/to/published/Wardrobe.Api.dll data restore ./backups/wardrobe-copy ./recovery/wardrobe-restored
```

Or use the owner-built project:

```powershell
dotnet run --project src/Wardrobe.Api --no-build --no-restore --no-launch-profile -- data restore ./backups/wardrobe-copy ./recovery/wardrobe-restored
```

The command validates exact schema compatibility with this release, SQLite integrity and references, and every manifest entry. The restored folder is published after those checks complete. The operation cannot replace an existing folder. On a schema mismatch, keep both the original and backup intact and use the matching app version. Existing schema upgrades require a separate approved recovery path.

Review the new location before switching the host configuration. Set WARDROBE_DATA_ROOT to its absolute path and run the normal interactive reset against that root:

```powershell
$env:WARDROBE_DATA_ROOT = (Resolve-Path ./recovery/wardrobe-restored).Path
dotnet /path/to/published/Wardrobe.Api.dll owner reset-password
```

Type RESET and enter the new masked password at the prompt. Restart the app with the new data root and sign in again. Confirm the wardrobe and its originals and thumbnails, saved outfits and wear history, and trip days and packed items. Keep the old path private and available until the restored instance is accepted. To roll back, stop the recovered instance and return WARDROBE_DATA_ROOT to the previous path before restarting.

If a hard crash leaves a .threadkeep-transfer-* sibling behind, keep it private. It may contain an incomplete SQLite copy or images. Check that no owner operation is running and verify the path is the abandoned temporary sibling before cleaning it up. If a command refuses a backup, check that the app is stopped, all directories are private and local with no links/reparse points, and the source and destination match the requirements above.

The code and procedure await the owner’s first end-to-end recovery rehearsal. [Release readiness](release-readiness.md)
