# Third-Party Notices

VaultSync is licensed under the MIT License. Some bundled helper tools and
redistributed binaries are provided under their own licenses.

This file is an index to the third-party license texts that ship with the
repository and release assets.

## Windows bundled rsync helper

Path: `tools/rsync/`

License texts:
- `tools/rsync/LICENSES/cwrsync-client-LICENSE.txt`
- `tools/rsync/LICENSES/Apache-2.0.txt`
- `tools/rsync/LICENSES/GPL-3.0.txt`

## macOS bundled rsync helper

Path: `tools/rsync-macos/`

License texts:
- `tools/rsync-macos/LICENSES/rsync-COPYING`
- `tools/rsync-macos/LICENSES/popt-COPYING`
- `tools/rsync-macos/LICENSES/openssl@3-LICENSE.txt`
- `tools/rsync-macos/LICENSES/lz4-LICENSE`
- `tools/rsync-macos/LICENSES/xxhash-LICENSE`
- `tools/rsync-macos/LICENSES/zstd-LICENSE`

## SharpZipLib

VaultSync uses SharpZipLib for portable ZIP AES archives. The MIT license
ships with the app and is available at `tools/licenses/sharpziplib-LICENSE.txt`.

## Notes

- Do not edit bundled third-party license texts unless you are updating the
  corresponding bundled dependency.
- If a new bundled binary or helper is added, add its license text to the
  repository and update this file in the same change.
