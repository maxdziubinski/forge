# Forge Crypto

Run Forge Crypto.exe or open Crypto from Forge. Settings contain preferences and recent tool IDs only. The OpenPGP key ring lasts for the lifetime of the tab.

## Workspaces

| Workspace | Operations |
| --- | --- |
| Hashing | MD5, SHA-1, SHA-224, SHA-256, SHA-384, SHA-512, SHA3-224/256/384/512, BLAKE2b-512, BLAKE2s-256, BLAKE3-256, CRC32. Hash text or files in one pass with one or more algorithms, compare a digest, add a salt before or after the input, or compute HMAC. CRC32 and BLAKE3 have no HMAC mode here. MD5 and SHA-1 are for legacy compatibility and are unsuitable for security-sensitive applications. |
| Encoding / Decoding | Base64, Base64URL, Base32, Base58 (Bitcoin alphabet), hex, binary, URL percent encoding, HTML entities, Unicode escapes, ASCII and UTF-8 byte sequences, and ROT13. Output can be transferred or swapped for the next operation. |
| Symmetric Encryption | AES-128-GCM, AES-256-GCM, and ChaCha20-Poly1305 for text or files. Use a password or a raw key, or generate a secure key. Text ciphertext, key, and metadata representations include hexadecimal and Base64. |
| PGP | Generate a passphrase-protected RSA key pair with a distinct encryption subkey, import public or private keys, export ASCII-armoured keys, inspect fingerprints, IDs, identities and expiration, encrypt for multiple recipients, decrypt, sign, and verify attached and detached signatures. |
| Password Tools | Random passwords from predefined or custom alphabets, random passphrases from the 7,776-word EFF list, and Argon2id, bcrypt and PBKDF2-SHA256 hashing and verification. |
| Utilities | Version 4 UUIDs, CSPRNG bytes, XOR, text-to-byte conversion, file checksum comparison, a ranged hex viewer, and probable hash format detection. |

### Usage details

- **Hashing.** Use **Show hashing options** to set salt encoding and placement, add algorithms, supply an expected digest in the selected output representation, or enter an HMAC key. The format dropdown applies to editor text. File mode always hashes original bytes. Random salts use 16 bytes and are shown in hex. HMAC with a salt applies HMAC to the concatenated data and salt in the configured order.
- **Encoding.** Base32 uses the RFC 4648 alphabet. Enabling padding requires canonical padding when decoding. Disabling it emits unpadded output and accepts both canonical forms. Whitespace can be ignored explicitly. The invalid text setting selects strict or replacement behavior for ASCII/UTF-8 conversions. Invalid encoded alphabets, hexadecimal/binary lengths, percent escapes, and noncanonical Base32/Base64 trailing bits are rejected. URL conversion treats `+` literally and encodes spaces as `%20`. HTML decoding follows .NET HTML entity support and preserves unrecognized entities. Unicode supports UTF-16 `\uXXXX` escapes and scalar `\UXXXXXXXX` escapes.
- **Files.** Open or drop a file in a file-capable area. Hashing, symmetric encryption, PGP operations, and checksum comparison stream file contents. Encoding and small text imports load UTF-8 text files up to 1 MiB. The standard editor input limit is 1 Mi characters. Decode, decrypt, or verify text input can use up to 8 Mi characters to accept longer encoded payloads. Use file mode for large or non-UTF-8 decrypted data. The hex viewer opens a range at a decimal offset.
- **Password estimates.** The generator independently samples uniformly from the deduplicated alphabet or word list with replacement. The displayed entropy is `length × log₂(alphabet size)`, or the corresponding word-count calculation. Enabled character classes join the allowed alphabet, so a generated password may omit a particular class. The estimate applies to the generator, and user-chosen or edited passwords can have substantially less entropy.
- **Password records.** Argon2id emits PHC records with version 19, bcrypt emits `$2b$`, and PBKDF2 stores `$pbkdf2-sha256$i=<iterations>$<salt>$<derived-key>` using unpadded Base64. The PBKDF2 text record is CryptoToolkit-specific. Verification reads parameters from the record and enforces resource bounds. Defaults are Argon2id with 64 MiB, three passes and one lane, bcrypt cost 12, and PBKDF2-SHA256 with 600,000 iterations. bcrypt rejects passwords exceeding 72 UTF-8 bytes or containing NUL.
- **OpenPGP.** Use **Key management** to import files or pasted keys. The session key list can hold multiple key rings and merges repeated imports by primary fingerprint. **Messages and files** uses clearly separate attached and detached signature operations. Compare fingerprints through a trusted channel before relying on a key identity. A valid signature proves that a corresponding imported key verifies the data. CryptoToolkit does not implement a trust database, certification workflows, smart-card access, or key servers. Generated keys are OpenPGP v4 RSA, encrypted messages use AES-256 with an OpenPGP modification detection code, and signatures use SHA-256. Encryption selects supported keys using binding, usage and expiration checks. Imported claims and revocation information may be incomplete. The attached verifier handles one-pass signed literal data, including compressed messages. The attached message shown as text is ASCII armour around a binary OpenPGP message, and cleartext-signed `PGP SIGNED MESSAGE` documents are outside this verifier’s scope. Decryption validates integrity and indicates embedded signatures separately from signature verification. OpenPGP compatibility has been tested against GnuPG 2.4.9 for RSA and imported Ed25519/Cv25519 keys. Kleopatra’s GUI was not independently tested.

### Security settings and compatibility

* The desktop app requires at least 600,000 PBKDF2 iterations for new password encryption and password records, bcrypt cost 10, or Argon2id with at least 19,456 KiB and two passes. Verification still accepts supported older costs. Prefer the Argon2id defaults for password storage. Salting a fast digest does not make it a password hash. HMAC requires a nonempty shared key.
* Generated secrets and raw keys start masked. Use Show only in private. Saving a generated password writes plaintext. Clear a raw key only after backing it up. HMAC and password fields clear when submitted. Imported key armour, JWTs and message editors are ordinary visible text.
* OpenPGP here is a compatibility profile. Prefer RSA 3072 or 4096 over the legacy 2048 option if RSA is needed. This is not a v6 key generator or an OpenPGP AEAD implementation. Verification accepts binary and canonical text document signatures, rejects MD5, SHA-1 and RIPEMD-160 document hashes and requires a reciprocal certification for signing subkeys. The result covers the signed content. It does not establish a trusted identity, current revocation status, key validity at signing time or authenticated filenames. Use a maintained OpenPGP client for full certificate policy and key lifecycle management.
* The stream APIs can emit data before a final tag, integrity code or signature has been checked. Use private staging and discard all output on failure, cancellation or a missing or invalid signature. The desktop app stages these operations. Keep staging and final files on a private, trusted volume with enough free space.

## Authenticated symmetric file format, version 1

The binary format is the same for files and for payloads displayed as Base64 or hexadecimal. File mode conventionally saves it with a `.ctk` extension. Integers are little-endian. The first 52 bytes are the header.

| Offset | Size | Value |
| --- | --- | --- |
| 0 | 8 | ASCII `CTKAEAD1` |
| 8 | 1 | Cipher ID. `1` is AES-128-GCM, `2` is AES-256-GCM, `3` is ChaCha20-Poly1305 |
| 9 | 1 | Key derivation ID. `0` is raw key with HKDF-SHA256, `1` is password with PBKDF2-HMAC-SHA256 |
| 10 | 2 | Reserved, both zero |
| 12 | 4 | PBKDF2 iteration count, 100,000–5,000,000, or zero for raw-key mode |
| 16 | 8 | Total plaintext length in bytes, from 0 to 1 TiB |
| 24 | 16 | Random derivation salt |
| 40 | 12 | Random base nonce |

1. Derive a per-payload AEAD key of the cipher’s size, 16 bytes for AES-128 and 32 for the other ciphers. With raw keys, use HKDF-SHA256 with the input key of the same size, the header salt, and `CTKAEAD1` followed by the single cipher ID byte as HKDF info. With passwords, use the UTF-8 password, header salt, and selected iteration count with PBKDF2-HMAC-SHA256.
2. Split the plaintext into chunks of 1,048,576 bytes, with a shorter final chunk only when needed. Empty plaintext has one zero-length chunk. Every frame is the AEAD ciphertext followed by its 16-byte authentication tag.
3. For each zero-based frame index, construct the nonce by XORing the final four bytes of the base nonce with the little-endian 32-bit index. Frame AAD is the complete 52-byte header followed by that same 32-bit index. Decryption verifies each tag, frame order and total length. The exposed metadata shows the base nonce and final frame tag. All frame tags travel in the payload.

The format is application-defined and has not had an independent security audit. The cryptographic primitives come from .NET and Bouncy Castle. Plaintext length and header metadata are visible to anyone with the encrypted file.

## Security and privacy

- Crypto operations run locally, with no automatic key storage. An OpenPGP private key export is an explicit save action and requires passphrase-protected private material. Imported unprotected keys may be used in memory and cannot be exported from CryptoToolkit.
- The app clears mutable cryptographic buffers where practical. Managed strings, UI controls, library internals, clipboard contents, operating system paging, and crash dumps can retain data outside that control. Explicit output copy buttons request exclusion from Windows clipboard history and cloud sync. The app provides no clipboard auto-clear timer.
- File output uses a same-directory staging file. The destination is published after successful processing. Replacing an existing file requires confirmation and a source file cannot be chosen as its own destination. Cancelled or failed operations clean up their staging file when possible. A process or operating system crash can leave a staging file, including plaintext from an interrupted decryption. Deleting the staging file does not securely erase it.
- File operations support cooperative cancellation between blocks. Individual library KDF and RSA operations can take time to reach a cancellation boundary. Disk space and file-system limits still apply.
- Use a high-entropy password or keep the random raw key separately. Salt, nonce and authentication tags are non-secret. XOR, ordinary hashing, checksums and encoding serve different purposes from authenticated encryption. Digest-format detection cannot identify which algorithm actually generated an arbitrary value.

## Architecture and dependencies

- `src/CryptoToolkit` contains the native Crypto workspaces and editors. Forge.UI supplies the controls and theme. The shell is a separate assembly.
- `src/CryptoToolkit.Core` contains stream-based cryptographic and file APIs, encoding, password and utility services, and format records. It has no WPF dependency.
- `tests/CryptoToolkit.Tests` contains xUnit tests for published digest and HMAC vectors, independent encrypted fixtures, encoding round trips, salts, password verification, corrupted or malformed data, file-output rollback, and optional GnuPG interoperability.
- The .NET platform supplies AES-GCM, HKDF, PBKDF2, the operating-system CSPRNG and encoding primitives. Bouncy Castle C# 2.7.0 supplies digest/HMAC, OpenPGP, Argon2id, bcrypt and portable ChaCha20-Poly1305. Microsoft `System.IO.Hashing` supplies CRC32. Package versions and content hashes are pinned in `packages.lock.json`.
- The embedded EFF long word list is credited to the Electronic Frontier Foundation and provided under Creative Commons Attribution 4.0. It ships inside the CryptoToolkit.Core assembly for offline use. [EFF word list announcement](https://www.eff.org/deeplinks/2016/07/new-wordlists-random-passphrases) · [EFF copyright policy](https://www.eff.org/copyright)


