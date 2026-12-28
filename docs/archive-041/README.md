# Local historical archive for consolidation 0.4.1

The two candidate work directories were preserved in full, losslessly, in the
existing main WOTS-Visuals repository's **ignored/local** archive vault:

`WOTS-Visuals/.local/visuals-041-consolidation/`

This is **not** Git history, a remote backup, a distributable release, or part
of the build inputs. The archive keeps local-only candidate material for manual
cleanup protection and older visual comparisons. Do not publish or share this
vault. No other external folders, installed game files, or editor installation
were searched for copying or included. Existing author/license notices remain
inside the archive.

See `archives.json` for names, exact byte and file counts, and SHA-256 hashes.
See `files.tsv` for each original relative file path, byte count and SHA-256.
Each ZIP includes the original top-level folder and all subfolders, including
empty directories. There are no exclusions. The archived data was streamed
from the two work trees and verified by decompressing every member, comparing
its byte count and SHA-256 to the original data read. Source directory file
list, size, and last-write timestamp were checked after the copy. No source
directory was changed or deleted. ZIP file permissions/NTFS hidden attributes
are not guaranteed preserved; file contents and paths are.

## Restore (on this computer)

1. Keep the main repository and its .local vault; backing up or moving only the
   Git-tracked source does **not** preserve the archive.
2. Check the selected archive SHA-256 against `archives.json` using
   `Get-FileHash -LiteralPath <zip> -Algorithm SHA256`.
3. Create a new, empty restoration folder. Do not point extraction at an
   existing candidate or game installation. For each selected ZIP run:
   `python -m zipfile -e <archive.zip> <new-empty-directory>`.
   This restores the original named work directory within that destination.
4. The per-file SHA-256 ledger is in files.tsv. Restore the two folders only
   when comparing/recovering historical material; current build and editable
   art validation are documented separately in the main library.

This archive protects only the two listed work directories; cleanup of every
other legacy or art directory requires the dependency audit separately.
