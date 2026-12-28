"""Local Sight packaging. Never pass secret values on the command line.

Requires Python 3.10+ and cryptography. Supply a previously Authenticode-signed
executable, or use the optional Jsign step with a local self-signed certificate.
The private directory must be OUTSIDE the source tree and the output directory.
"""
import argparse
import base64
import getpass
import hashlib
import os
from pathlib import Path
import re
import shutil
import subprocess
import sys
from datetime import datetime, timedelta, timezone

from cryptography import x509
from cryptography.hazmat.primitives import hashes, serialization as ser
from cryptography.hazmat.primitives.asymmetric import padding, rsa
from cryptography.hazmat.primitives.serialization import pkcs12
from cryptography.x509.oid import ExtendedKeyUsageOID, NameOID

ROOT = Path(__file__).resolve().parents[1]
PUBLIC = ROOT / "assets" / "updates.xml"
FIXTURE = ROOT / "tests" / "update-fixture.txt"
PADDING = padding.PKCS1v15()


def pin():
    match = re.fullmatch(r"<RSAKeyValue><Modulus>([A-Za-z0-9+/]{512})</Modulus>"
                         r"<Exponent>AQAB</Exponent></RSAKeyValue>", PUBLIC.read_text().strip())
    if not match:
        raise ValueError("Invalid Sight update public key")
    modulus = int.from_bytes(base64.b64decode(match[1]), "big")
    return rsa.RSAPublicNumbers(65537, modulus).public_key()


def secret(path):
    value = path.read_bytes().strip() if path else getpass.getpass("Signing passphrase: ").encode()
    if len(value) < 16 or len(value) > 1023:
        raise ValueError("Use a strong passphrase of at least 16 characters")
    return value


def initialize(directory, password, self_sign):
    if PUBLIC.exists() or FIXTURE.exists():
        raise ValueError("Update key already pinned. Initial setup is only for a new project.")
    directory.mkdir(mode=0o700, parents=True, exist_ok=False)
    encrypted = ser.BestAvailableEncryption(password)
    update = rsa.generate_private_key(public_exponent=65537, key_size=3072)
    (directory / "updates.key").write_bytes(
        update.private_bytes(ser.Encoding.PEM, ser.PrivateFormat.PKCS8, encrypted))
    modulus = update.public_key().public_numbers().n.to_bytes(384, "big")
    if self_sign:
        # Distinct keys: the update signer never doubles as an Authenticode signer.
        code = rsa.generate_private_key(public_exponent=65537, key_size=3072)
        name = x509.Name([x509.NameAttribute(NameOID.COMMON_NAME, "Sight (self-signed project build)")])
        now = datetime.now(timezone.utc)
        certificate = (x509.CertificateBuilder().subject_name(name).issuer_name(name)
            .public_key(code.public_key()).serial_number(x509.random_serial_number())
            .not_valid_before(now - timedelta(minutes=10)).not_valid_after(now + timedelta(days=1095))
            .add_extension(x509.BasicConstraints(ca=False, path_length=None), critical=True)
            .add_extension(x509.KeyUsage(True, False, False, False, False, False, False, None, None), critical=True)
            .add_extension(x509.ExtendedKeyUsage([ExtendedKeyUsageOID.CODE_SIGNING]), critical=False)
            .sign(code, hashes.SHA256()))
        (directory / "code.pfx").write_bytes(pkcs12.serialize_key_and_certificates(
            b"Sight", code, certificate, None, encrypted))
    encoded = base64.b64encode(modulus).decode()
    PUBLIC.write_text(f"<RSAKeyValue><Modulus>{encoded}</Modulus><Exponent>AQAB</Exponent></RSAKeyValue>\n")
    # This inert six-byte fixture is used only for mock download tests.
    FIXTURE.write_text(base64.b64encode(update.sign(b"sample", PADDING, hashes.SHA256())).decode() + "\n")
    pin().verify(base64.b64decode(FIXTURE.read_text()), b"sample", PADDING, hashes.SHA256())


def verify(directory):
    data = (directory / "Sight.exe").read_bytes()
    digest = hashlib.sha256(data).hexdigest()
    signature = (directory / "Sight.exe.sig").read_bytes()
    pin().verify(signature, data, PADDING, hashes.SHA256())
    checksum = f"{digest}  Sight.exe"
    if (directory / "SHA256.txt").read_text().strip() != checksum:
        raise ValueError("Checksum mismatch")
    expected = metadata(data, signature)
    if (directory / "release-metadata.txt").read_text() != expected:
        raise ValueError("Release metadata mismatch")
    print(f"Verified Sight.exe, {len(data)} bytes, SHA-256 {digest}")


def metadata(data, signature):
    return (f"<!-- sight-dist-v1 {len(data)} {hashlib.sha256(data).hexdigest()} -->\n"
            f"<!-- sight-sign-v1 {base64.b64encode(signature).decode()} -->\n")


def pack(args, directory, password):
    if not args.exe or not args.exe.is_file():
        raise ValueError("Specify a freshly built --exe")
    key = ser.load_pem_private_key((args.keys / "updates.key").read_bytes(), password)
    if key.public_key().public_numbers() != pin().public_numbers():
        raise ValueError("The private key does not match the embedded public key")
    directory.mkdir(mode=0o700, parents=True, exist_ok=False)
    target = directory / "Sight.exe"
    shutil.copyfile(args.exe, target)
    if args.jsign:
        if not args.password_file:
            raise ValueError("Jsign requires --password-file")
        subprocess.run(["java", "-jar", str(args.jsign), "--keystore", str(args.keys / "code.pfx"),
                        "--storetype", "PKCS12", "--storepass", "file:" + str(args.password_file.resolve()),
                        "--name", "Sight", "--alg", "SHA-256", str(target)], check=True)
    data = target.read_bytes()
    if len(data) > 32 * 1024 * 1024 or not data.startswith(b"MZ"):
        raise ValueError("Expected a Windows executable up to 32 MiB")
    signature = key.sign(data, PADDING, hashes.SHA256())
    (directory / "Sight.exe.sig").write_bytes(signature)
    (directory / "SHA256.txt").write_text(f"{hashlib.sha256(data).hexdigest()}  Sight.exe\n")
    (directory / "release-metadata.txt").write_text(metadata(data, signature))
    verify(directory)


def main():
    os.umask(0o077)
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("action", choices=["init", "pack", "verify"])
    parser.add_argument("--keys", type=Path, help="Private directory outside the checkout")
    parser.add_argument("--password-file", type=Path, help="Private passphrase file outside the checkout")
    parser.add_argument("--self-sign", action="store_true", help="Create a separate self-signed code certificate during init")
    parser.add_argument("--exe", type=Path)
    parser.add_argument("--output", type=Path)
    parser.add_argument("--jsign", type=Path, help="Optional verified Jsign CLI jar for local code signing")
    args = parser.parse_args()
    if args.action != "init" and args.output is None:
        parser.error("--output is required")
    if args.action == "verify":
        verify(args.output)
        return
    if not args.keys:
        parser.error("--keys is required")
    for path in (args.keys, args.password_file):
        if path and (path.resolve().is_relative_to(ROOT) or
                     args.output and path.resolve().is_relative_to(args.output.resolve())):
            parser.error("Signing material must be outside the source and release directories")
    if args.output and args.output.resolve().is_relative_to(args.keys.resolve()):
        parser.error("Keep releases separate from private keys")
    password = secret(args.password_file)
    if args.action == "init":
        initialize(args.keys.resolve(), password, args.self_sign)
    else:
        pack(args, args.output.resolve(), password)


if __name__ == "__main__":
    try:
        main()
    except (ValueError, OSError) as e:
        sys.exit(str(e))
