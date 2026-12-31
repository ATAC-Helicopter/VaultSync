# Backup encryption

In **Settings → Backups**, choose the backup format, ZIP compression, and default protection independently.

| Setting | Options |
| --- | --- |
| **Backup format** | **Folder** copies files into a directory. **ZIP** bundles them into an archive. |
| **ZIP compression** | **Automatic** uses the file type to balance size and speed. **Fast** favors speed. **None** stores files without compression. |
| **Default protection** | **No encryption**, **VaultSync encrypted (.vse)**, or **Portable ZIP AES (.zip)**. Both encrypted options create an archive, including when the backup format is **Folder**. |

**VaultSync encrypted** stores `data.vse` and encrypts file names and contents together. Restore it using VaultSync and the password. **Portable ZIP AES** stores `data.aes.zip` and encrypts the file contents with WinZip AES-256. File names and ZIP metadata remain visible. VaultSync and AES-compatible tools such as 7-Zip can extract the files with the password. An empty set of files cannot be backed up as a password-protected portable ZIP.

## Enable encryption

### Use one password for all projects

1. Open **Settings**.
2. Under **Default protection**, choose **VaultSync encrypted (.vse)** or **Portable ZIP AES (.zip)**.
3. Enter a long, unique password and select **Set password**.

Projects using **Inherit global** will now create encrypted backups.

### Encrypt one project

1. Open **Projects** or **Backups**.
2. Select the project.
3. Change its encryption policy to **Encrypted**.
4. Use the project password action to set and save its password.

A project set to **Plain** remains unencrypted even when global encryption is enabled. A project set to **Encrypted** uses the configured archive protection format. If the global selection is **No encryption**, explicitly encrypted projects keep the last selected encrypted format, with `.vse` as the initial default.

## What happens during backup

For an encrypted backup, VaultSync:

1. collects the project files allowed by its preset
2. stages the archive in a local private workspace
3. encrypts the archive locally
4. uploads the encrypted `data.vse` or `data.aes.zip` file to the destination
5. removes the temporary local archive after the operation

The destination does not receive a completed plaintext `data.zip` before encryption.

VaultSync also writes `.vaultsync_crypto.json` beside the encrypted archive. This file describes the encryption format and contains no password or encryption key.

## How the encryption works

The current VaultSync encrypted archive format uses:

- AES-256-CBC to encrypt the archive
- HMAC-SHA-256 to detect an incorrect password or modified backup
- PBKDF2-HMAC-SHA-256 to derive encryption keys from the password
- a new random salt and IV for every backup
- 210,000 PBKDF2 iterations by default

Separate encryption and authentication keys are derived for each archive. The random salt and IV mean that two backups created with the same files and password still produce different encrypted data.

Before restoring a `.vse`, VaultSync validates the encrypted format and verifies its HMAC. Portable ZIP uses the WinZip AES password derivation and per-file authentication prescribed by that format. Choose `.vse` when you need to hide file names or want VaultSync's stronger password derivation. Use a long, unique password for either format. [WinZip AES specification](https://www.winzip.com/en/support/aes-encryption/)

## Where the password is stored

VaultSync stores a non-secret reference in its configuration. The password itself is stored using the operating system's credential protection:

- Windows: DPAPI, scoped to the current Windows user
- macOS: the current user's Keychain
- Linux: Secret Service through `secret-tool`

Passwords are not included in metadata sync. On another computer, enter the original password when prompted, or enroll it locally. Keep `.vaultsync_crypto.json` beside the archive when moving a backup for VaultSync to recognize its protected format. An AES-compatible ZIP utility can use `data.aes.zip` directly.

If secure credential storage is unavailable, VaultSync can use session-only storage when that option is explicitly enabled. The password then remains available only until the app session ends.

## Open or restore an encrypted backup

Open or restore the backup normally from the **Backups** page.

VaultSync first tries the password saved for the project, followed by the global encryption password when applicable. If no saved password is available, VaultSync asks for one.

After successful verification, VaultSync decrypts the archive into a local temporary workspace and continues with the selected open or restore operation.

Decrypted open-folder content remains available for the configured unlock timeout. Use **Lock now** in the encryption settings to close and remove VaultSync-managed decrypted workspaces early.

## Change a password

Changing the configured password affects future backups. Existing encrypted backups still require the password used when they were created. Leading and trailing spaces are part of the password. VaultSync also recognizes the trimmed form when an older `.vse` was written by a version that removed those spaces.

Use the encrypted-backup key rotation action to re-encrypt existing backups with a new password in their original protection format. Keep the old password available until rotation finishes successfully.

## Important password guidance

- Use a long, unique password.
- Store the password in a trusted password manager.
- Keep a recovery copy somewhere separate from the computer running VaultSync.
- Do not remove the old password until existing backups have been rotated or retired.
- Test an encrypted restore before relying on it as your only recovery copy.

VaultSync cannot recover a forgotten encryption password. There is no master key or recovery backdoor.

## Local temporary files

The destination stores the encrypted backup, but VaultSync must process readable project data on the source computer.

During backup, a compressed plaintext archive temporarily exists in VaultSync's local temporary directory before it is encrypted. During open or restore, decrypted files temporarily exist on the computer performing the operation.

VaultSync cleans these managed temporary files after use and after handled failures when possible. For local-at-rest protection, enable full-disk encryption such as BitLocker, FileVault, or LUKS.

## Metadata sync

Metadata sync may carry:

- whether a backup is encrypted
- the project's encryption policy
- the non-secret credential reference
- the non-secret encryption format descriptor

Metadata sync never carries the encryption password or derived encryption keys.

## Plain and encrypted backups

Plain and encrypted backups can exist together. Each backup keeps its own encryption state, so older plain backups remain usable and existing encrypted backups continue to use the password with which they were created.
