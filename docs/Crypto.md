# Forge Crypto

[Handbook](README.md) · [File format and interoperability](../CRYPTO.md)

Open **Crypto** in Full or launch Forge Crypto. Press Ctrl+K and enter a bold tool name below. Use throwaway data for your first run. No key server or account is required.

## Hash generator

Check whether bytes match a trusted digest. Choose **SHA-256**, UTF-8 input and lowercase hex output. Enter `abc` with no newline, then **Generate hash**. Expect `ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad`. For downloads use file input so the original bytes are read. Expand hashing options to enter a digest in the selected output format, choose additional algorithms, supply an HMAC key or prepend/append a salt. A comparison should match only for the same bytes and settings.

![SHA-256 of a short demonstration sentence](screenshots/hash.png)

SHA-2, SHA-3, BLAKE2 and BLAKE3 are available. Use the algorithm specified by your source. MD5 and SHA-1 are legacy compatibility choices with broken collision resistance. CRC32 checks accidental corruption. A bare digest cannot establish authorship. HMAC authenticates data with a shared secret. Select HMAC-SHA256 using the SHA-256 and HMAC options, supply the shared key locally, and compare the expected tag. Match key encoding and salt placement on both sides. CRC32 and BLAKE3 have no HMAC mode here. A salted fast hash is a demonstration, not a password storage scheme.

## Encoding & decoding

To move bytes through a text field choose Base64 → Encode, enter `Hello, Forge!` and click **Convert**. Expect `SGVsbG8sIEZvcmdlIQ==`. Use the result as input and switch to Decode to recover the message. Base64URL, Base32, Base58, hex, binary, URL escapes, HTML entities, Unicode escapes, ASCII, UTF-8 byte lists and ROT13 cover other interchange formats. Match padding, whitespace and invalid-byte handling to the source. In URL conversion a plus sign stays literal. Anyone can reverse an encoding.

![Base64 conversion with padding enabled](screenshots/encoding.png)

## Encryption

For a private file, start with a copy of a small note.

1. Choose **Encrypt**, file input, AES-256-GCM and password mode. Use a new long passphrase. Keep the supplied derivation settings unless you have a specific compatibility requirement.
2. Choose the note and a new destination. Save the encrypted payload separately. The original remains readable.
3. Choose **Decrypt**, select the encrypted file, supply the same passphrase and write to a new filename. Compare the recovered bytes with the original before relying on your backup.

AES-128-GCM and ChaCha20-Poly1305 are alternatives. Raw-key mode needs the exact key bytes in the selected representation. Store a generated key separately before closing. The password path uses PBKDF2-SHA256 with at least 600,000 iterations for new encryption. Older supported files remain readable. Password and HMAC fields clear after submission. Raw keys stay available for reuse until cleared or the tab closes. For text keep the entire Base64 or hex payload including the header. Wrong passwords, incomplete ciphertext or changed bytes prevent successful authentication. There is no recovery service. The versioned `.ctk` format exposes metadata including length and has no independent security audit. A crash can leave a plaintext staging file.

## OpenPGP

Use this for exchanging data with someone who already uses OpenPGP. For a rehearsal work entirely with disposable keys.

1. Open **Key management → Generate RSA key pair**. Enter a demonstration name, optional email, key size and validity in days. Prefer RSA 3072 or 4096. Set a unique private-key passphrase and generate the pair. Confirm the new fingerprint in Session keys.
2. **Export public** for sharing. **Export private** only to protected backup storage. The private export must be passphrase protected. Test a re-import before depending on the backup. The in-memory key ring disappears with the tab.
3. For a recipient, import their public key as armour or a file. Confirm the full fingerprint over a separate trusted channel. A displayed identity alone proves nothing.
4. Under **Messages and files**, encrypt a short note to the demo recipient. Decrypt the result with the matching private key and passphrase. Expect the original note. For multiple recipients include yourself if you need to read it later.
5. Sign a demo file with the private key. For a detached signature keep the original file unchanged and supply both files to detached verification. For an attached signature use the signed message itself. Verify against the imported public key. A changed file should fail. Decryption alone is not signature verification.

![Disposable identity in the RSA generation form before generation](screenshots/openpgp.png)

The generator uses v4 RSA keys with an encryption subkey. The verifier checks document signatures and reciprocal signing-subkey bindings. It rejects legacy MD5, SHA-1 and RIPEMD-160 document signatures. A math match does not establish identity, current key status or trust. No persistent key vault, trust database, key server, smart card or cleartext-signed message verification is provided. Never paste real private keys into issues or screenshots.

## Password tools

For a new login, select password generation, set length and alphabet, then generate. A length of 24 produces a fresh 24-character value. Selecting classes joins them into one alphabet and does not guarantee one of each. For a memorable phrase select passphrases, choose six words and a separator, then generate. Use Show in private or Copy, then save the result in your password manager. Save plaintext creates a readable file. Clear the field when finished. Do not reuse a documentation example.

To study verification, use disposable text, select Argon2id and generate a password record. Copy the complete record into verification with the same text. Expect a match, then a failure after changing one character. Costs and salt travel in the record. Argon2id defaults to 64 MiB, three passes and one lane. bcrypt and PBKDF2-SHA256 are provided for compatibility. bcrypt rejects NUL and inputs above 72 UTF-8 bytes. The PBKDF2 text format is specific to this toolkit. Expensive operations may take time to cancel.

## Byte utilities

Choose the utility from Tool and run its action. Generate a v4 UUID for a test identifier or request 16 secure random bytes in hex for 32 hex digits. For XOR, supply two equal-length hex values such as `0F` and `F0` to obtain `FF`. XOR here is a byte exercise. Use Text-to-byte converter with UTF-8 to inspect `A` as hexadecimal 41. Compare two copies of a file with SHA-256 to see a match. For a large file, open the hexadecimal viewer at decimal offset 0 and choose a short range. Likely hash format detection suggests candidates from the representation and length. It cannot identify provenance or verify a password.

## Token & certificate

Select JWT, paste the synthetic three-part value `e30.eyJzdWIiOiJkZW1vIn0.eA` and run. The unverified claims show `sub` equal to `demo`. For a certificate choose X.509 and paste a public PEM certificate or Base64 DER. Expect subject, issuer, dates and a SHA-256 fingerprint. Input is capped at 128 Ki characters. No token signature, trust chain, hostname or revocation checks are performed. Treat tokens as credentials. Never supply a private key.
