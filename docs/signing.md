# Sight signing and release verification

Sight 2.4.1 only checks release metadata and notifies the user. It never downloads a package. Keep signing published packages for users who verify downloads manually and for the 2.4.0 client, which still has an installer.

Windows can read an Authenticode signature in the executable. The 2.4.0 installer also verifies a detached RSA-3072 PKCS#1 v1.5 signature with SHA-256 over the final executable. The corresponding public key lives in [assets/updates.xml](../assets/updates.xml).

A self-signed Windows certificate does not establish a publicly verified publisher. Do not install a project certificate into a system trust store to suppress a warning. If Microsoft Defender blocks an executable, leave it quarantined and submit the exact flagged file to [Microsoft for review](https://www.microsoft.com/en-us/wdsi/filesubmission).

## Verify a local package

The maintainer package contains `Sight.exe`, `Sight.exe.sig`, `SHA256.txt` and `release-metadata.txt`. Use a checkout you trust with Python 3.10 or later and the `cryptography` package.

```powershell
python tools/release.py verify --output C:\SightBuilds\2.4.0
Get-FileHash C:\SightBuilds\2.4.0\Sight.exe -Algorithm SHA256
Get-AuthenticodeSignature C:\SightBuilds\2.4.0\Sight.exe | Format-List Status,StatusMessage,SignerCertificate
```

The first command checks the file’s detached signature against the project’s update public key, recalculates its checksum and checks the release metadata. A Windows trust warning is expected for a self-signed certificate. Each app download remains a single portable EXE.

## Package a new version

1. Bump both version attributes in [Assembly.cs](../src/Assembly.cs) and the Windows job’s expected version. Run `Build.cmd` and `Build.cmd test`. Verify real display placement, the tray and Snipping Tool on a supported Windows machine.
2. Start with a fresh executable. For a publicly trusted certificate, sign with your provider or Windows SDK SignTool. For example, select a certificate from the current user’s Personal store and use your provider’s RFC 3161 timestamp server.

   ```powershell
   signtool sign /sha1 $env:SIGHT_CERT_THUMBPRINT /fd SHA256 /tr $env:SIGHT_TIMESTAMP_URL /td SHA256 .\Sight.exe
   signtool verify /pa /v .\Sight.exe
   ```

3. Generate release metadata in a new, separate output directory. The program prompts for the signing passphrase. Keep it and the private key files outside Git, CI logs and release assets.

   ```powershell
   python tools/release.py pack --exe Sight.exe --keys C:\Private\Sight --output C:\SightBuilds\2.4.0
   ```

   For a local self-signed build, skip the provider step and add `--jsign path-to-the-verified-jsign.jar` and `--password-file path-to-a-protected-passphrase-file` to the packaging command. This signs the EXE with the separate project `code.pfx` using Jsign before generating the update signature. The project build used Jsign 7.5. Avoid modifying the EXE after packaging.

4. Run the verification command above. Keep the signed executable under 32 MiB. Test the update from the previous version using a writable directory with spaces in its name.
5. For a normal release, attach `Sight.exe`, `Sight.exe.sig` and `SHA256.txt` and paste the complete `sight-sign-v1` comment from `release-metadata.txt` on its own line in the release notes.
6. For a static tag, place the files in `dist/` on the release tag only. Include **both** lines from `release-metadata.txt` exactly once in the release notes, each on its own line. The first specifies the size and checksum at the fixed tag path. The second contains the detached signature. Keep older releases accessible for manual rollback.
7. Publish only after checking the tag matches the executable assembly version and the user-facing download links resolve to those bytes. Drafts and prereleases are ignored.

## Key custody

Keep encrypted backups of `updates.key` and any `code.pfx` in private storage. Save the passphrase separately. Losing the update private key prevents issuing updates that existing 2.4.0 clients will accept. A planned key rotation needs a transition build signed with the current key.

`tools/release.py init` is for a brand-new independent project only. It refuses to replace the existing trust key or signed test fixture. The public fixture authenticates the six-byte test text `sample`. It contains no secret. The private update signer is never needed to build or run tests.
