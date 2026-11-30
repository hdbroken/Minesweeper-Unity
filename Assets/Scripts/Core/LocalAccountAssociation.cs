using System;
using System.IO;
using System.Security.Cryptography;

namespace Minesweeper.Accounts
{
    public enum AssociationResult
    {
        Linked,
        AlreadyLinked,
        VerificationRequired,
        Conflict,
        StorageUnavailable
    }

    /// <summary>Stores a write-once association independently of gameplay and provider sessions.</summary>
    internal sealed class LocalAccountAssociation
    {
        private const byte SchemaVersion = 1;
        private const int FingerprintSize = 32;
        private const int GuestIdSize = 16;
        private const int RecordSize = 1 + GuestIdSize + 2 * FingerprintSize;
        private readonly string _path;
        private readonly Guid _guestId;

        internal LocalAccountAssociation(string directory, Guid guestId)
        {
            _path = Path.Combine(directory, "account-association.bin");
            _guestId = guestId;
        }

        internal bool Matches(AccountReply identity)
        {
            try
            {
                return ReadExisting(identity) == AssociationResult.AlreadyLinked;
            }
            catch (IOException)
            {
                return false;
            }
            catch (UnauthorizedAccessException)
            {
                return false;
            }
        }

        internal AssociationResult Confirm(AccountReply identity)
        {
            if (_guestId == Guid.Empty)
            {
                return AssociationResult.StorageUnavailable;
            }

            try
            {
                AssociationResult? existing = ReadExisting(identity);
                if (existing.HasValue)
                {
                    return existing.Value;
                }

                Directory.CreateDirectory(Path.GetDirectoryName(_path));
                return Publish(identity);
            }
            catch (IOException)
            {
                return AssociationResult.StorageUnavailable;
            }
            catch (UnauthorizedAccessException)
            {
                return AssociationResult.StorageUnavailable;
            }
        }

        private AssociationResult Publish(AccountReply identity)
        {
            string temporaryPath = _path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                byte[] salt = new byte[FingerprintSize];
                using (RandomNumberGenerator random = RandomNumberGenerator.Create())
                {
                    random.GetBytes(salt);
                }

                using (FileStream stream = new FileStream(temporaryPath, FileMode.CreateNew, FileAccess.Write))
                using (BinaryWriter writer = new BinaryWriter(stream))
                {
                    writer.Write(SchemaVersion);
                    writer.Write(_guestId.ToByteArray());
                    writer.Write(salt);
                    writer.Write(Fingerprint(salt, identity));
                    writer.Flush();
                    stream.Flush(true);
                }

                try
                {
                    // Publishing without replacement protects the winning link across concurrent callers.
                    File.Move(temporaryPath, _path);
                    return AssociationResult.Linked;
                }
                catch (IOException)
                {
                    return ReadExisting(identity) ?? AssociationResult.StorageUnavailable;
                }
            }
            finally
            {
                TryRemoveTemporaryFile(temporaryPath);
            }
        }

        private AssociationResult? ReadExisting(AccountReply identity)
        {
            try
            {
                using (FileStream stream = File.OpenRead(_path))
                using (BinaryReader reader = new BinaryReader(stream))
                {
                    if (stream.Length != RecordSize || reader.ReadByte() != SchemaVersion)
                    {
                        return AssociationResult.StorageUnavailable;
                    }

                    if (new Guid(reader.ReadBytes(GuestIdSize)) != _guestId)
                    {
                        return AssociationResult.Conflict;
                    }

                    byte[] salt = reader.ReadBytes(FingerprintSize);
                    byte[] saved = reader.ReadBytes(FingerprintSize);
                    return CryptographicOperations.FixedTimeEquals(saved, Fingerprint(salt, identity))
                        ? AssociationResult.AlreadyLinked : AssociationResult.Conflict;
                }
            }
            catch (FileNotFoundException)
            {
                return null;
            }
            catch (DirectoryNotFoundException)
            {
                return null;
            }
        }

        private static byte[] Fingerprint(byte[] salt, AccountReply identity)
        {
            using (HMACSHA256 hmac = new HMACSHA256(salt))
            using (MemoryStream input = new MemoryStream())
            using (BinaryWriter writer = new BinaryWriter(input))
            {
                // BinaryWriter prefixes each string with its length, separating issuer and subject unambiguously.
                writer.Write(identity.Issuer);
                writer.Write(identity.UserId);
                writer.Flush();
                return hmac.ComputeHash(input.ToArray());
            }
        }

        private static void TryRemoveTemporaryFile(string path)
        {
            try
            {
                File.Delete(path);
            }
            catch (IOException)
            {
                // An orphan with a unique name is never read as a committed association.
            }
            catch (UnauthorizedAccessException)
            {
                // An orphan with a unique name is never read as a committed association.
            }
        }
    }
}
