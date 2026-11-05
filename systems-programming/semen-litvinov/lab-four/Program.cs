using System.Numerics;
using System.Security.Cryptography;
using System.Text;

namespace BlowfishCrypt
{
    /// <summary>Алгоритм Blowfish (блок 64 бита, ключ 32-448 бит, 16 раундов).</summary>
    public class Blowfish
    {
        public const int BlockSize = 8;

        // Начальные значения P-массива и S-блоков - дробная часть числа пи
        // (18 + 4*256 = 1042 слова по 32 бита). Вычисляются один раз при запуске.
        private static readonly uint[] PiWords = ComputePiWords(18 + 4 * 256);

        private readonly uint[] _p = new uint[18];
        private readonly uint[,] _s = new uint[4, 256];

        public Blowfish(byte[] key)
        {
            if (key.Length < 4 || key.Length > 56)
                throw new ArgumentException("Длина ключа Blowfish: от 4 до 56 байт.");

            Array.Copy(PiWords, 0, _p, 0, 18);
            for (int i = 0; i < 4; i++)
                for (int j = 0; j < 256; j++)
                    _s[i, j] = PiWords[18 + i * 256 + j];

            // Наложение ключа на P-массив (ключ используется циклически)
            int k = 0;
            for (int i = 0; i < 18; i++)
            {
                uint data = 0;
                for (int b = 0; b < 4; b++)
                {
                    data = (data << 8) | key[k];
                    k = (k + 1) % key.Length;
                }
                _p[i] ^= data;
            }

            // Замена P-массива и S-блоков результатами шифрования нулевого блока
            uint l = 0, r = 0;
            for (int i = 0; i < 18; i += 2)
            {
                EncryptBlock(ref l, ref r);
                _p[i] = l; _p[i + 1] = r;
            }
            for (int i = 0; i < 4; i++)
                for (int j = 0; j < 256; j += 2)
                {
                    EncryptBlock(ref l, ref r);
                    _s[i, j] = l; _s[i, j + 1] = r;
                }
        }

        /// <summary>Вычисляет count 32-битных слов дробной части числа пи (формула Мэчина).</summary>
        private static uint[] ComputePiWords(int count)
        {
            int bits = count * 32, guard = 64;
            BigInteger one = BigInteger.One << (bits + guard);

            BigInteger Arctan(int x)   // arctg(1/x) рядом Тейлора в фиксированной точке
            {
                BigInteger x2 = x * x, term = one / x, sum = term;
                int n = 1, sign = -1;
                while (!term.IsZero)
                {
                    term /= x2; n += 2;
                    sum += sign * (term / n);
                    sign = -sign;
                }
                return sum;
            }

            BigInteger pi = 16 * Arctan(5) - 4 * Arctan(239);
            BigInteger frac = pi - 3 * one;
            var words = new uint[count];
            for (int i = 0; i < count; i++)
                words[i] = (uint)((frac >> (bits + guard - 32 * (i + 1))) & 0xFFFFFFFF);
            return words;
        }

        private uint F(uint x) =>
            ((_s[0, x >> 24] + _s[1, (x >> 16) & 0xFF]) ^ _s[2, (x >> 8) & 0xFF]) + _s[3, x & 0xFF];

        private void EncryptBlock(ref uint l, ref uint r)
        {
            for (int i = 0; i < 16; i++)
            {
                l ^= _p[i];
                r ^= F(l);
                (l, r) = (r, l);
            }
            (l, r) = (r, l);
            r ^= _p[16];
            l ^= _p[17];
        }

        private void DecryptBlock(ref uint l, ref uint r)
        {
            for (int i = 17; i > 1; i--)
            {
                l ^= _p[i];
                r ^= F(l);
                (l, r) = (r, l);
            }
            (l, r) = (r, l);
            r ^= _p[1];
            l ^= _p[0];
        }

        /// <summary>Шифрование одного 8-байтного блока (in-place).</summary>
        public void EncryptBlock(byte[] buf, int offset)
        {
            uint l = ReadUInt32BE(buf, offset), r = ReadUInt32BE(buf, offset + 4);
            EncryptBlock(ref l, ref r);
            WriteUInt32BE(buf, offset, l); WriteUInt32BE(buf, offset + 4, r);
        }

        /// <summary>Расшифрование одного 8-байтного блока (in-place).</summary>
        public void DecryptBlock(byte[] buf, int offset)
        {
            uint l = ReadUInt32BE(buf, offset), r = ReadUInt32BE(buf, offset + 4);
            DecryptBlock(ref l, ref r);
            WriteUInt32BE(buf, offset, l); WriteUInt32BE(buf, offset + 4, r);
        }

        private static uint ReadUInt32BE(byte[] b, int o) =>
            ((uint)b[o] << 24) | ((uint)b[o + 1] << 16) | ((uint)b[o + 2] << 8) | b[o + 3];

        private static void WriteUInt32BE(byte[] b, int o, uint v)
        {
            b[o] = (byte)(v >> 24); b[o + 1] = (byte)(v >> 16);
            b[o + 2] = (byte)(v >> 8); b[o + 3] = (byte)v;
        }

        /// <summary>Режим CBC + дополнение PKCS7.</summary>
        public byte[] EncryptCbc(byte[] data, byte[] iv)
        {
            int pad = BlockSize - data.Length % BlockSize;
            var buf = new byte[data.Length + pad];
            Array.Copy(data, buf, data.Length);
            for (int i = data.Length; i < buf.Length; i++) buf[i] = (byte)pad;

            var prev = (byte[])iv.Clone();
            for (int off = 0; off < buf.Length; off += BlockSize)
            {
                for (int i = 0; i < BlockSize; i++) buf[off + i] ^= prev[i];
                EncryptBlock(buf, off);
                Array.Copy(buf, off, prev, 0, BlockSize);
            }
            return buf;
        }

        public byte[] DecryptCbc(byte[] data, byte[] iv)
        {
            if (data.Length == 0 || data.Length % BlockSize != 0)
                throw new CryptographicException("Некорректная длина шифртекста.");

            var buf = new byte[data.Length];
            var prev = (byte[])iv.Clone();
            var cur = new byte[BlockSize];
            for (int off = 0; off < data.Length; off += BlockSize)
            {
                Array.Copy(data, off, cur, 0, BlockSize);
                Array.Copy(data, off, buf, off, BlockSize);
                DecryptBlock(buf, off);
                for (int i = 0; i < BlockSize; i++) buf[off + i] ^= prev[i];
                Array.Copy(cur, prev, BlockSize);
            }

            int pad = buf[^1];
            if (pad < 1 || pad > BlockSize)
                throw new CryptographicException("Ошибка дополнения (PKCS7).");
            return buf[..^pad];
        }
    }

    /// <summary>Шифрование и расшифрование файла: формат
    /// "BFS1" | соль(16) | IV(8) | шифртекст | HMAC-SHA256(32).</summary>
    public static class FileCipher
    {
        private static readonly byte[] Magic = Encoding.ASCII.GetBytes("BFS1");
        private const int SaltSize = 16, IvSize = 8, MacSize = 32, Iterations = 100_000;

        /// <summary>Сеансовый ключ: пароль -> SHA-256 (хэш пароля) -> PBKDF2 с солью
        /// -> 64 байта: 32 байта ключа Blowfish + 32 байта ключа HMAC.</summary>
        private static (byte[] encKey, byte[] macKey) DeriveKeys(string password, byte[] salt)
        {
            byte[] passwordHash = SHA256.HashData(Encoding.UTF8.GetBytes(password));
            byte[] material = Rfc2898DeriveBytes.Pbkdf2(
                passwordHash, salt, Iterations, HashAlgorithmName.SHA256, 64);
            return (material[..32], material[32..]);
        }

        public static void Encrypt(string inPath, string outPath, string password)
        {
            byte[] plain = File.ReadAllBytes(inPath);
            byte[] salt = RandomNumberGenerator.GetBytes(SaltSize);
            byte[] iv = RandomNumberGenerator.GetBytes(IvSize);
            var (encKey, macKey) = DeriveKeys(password, salt);

            byte[] cipher = new Blowfish(encKey).EncryptCbc(plain, iv);

            using var ms = new MemoryStream();
            ms.Write(Magic); ms.Write(salt); ms.Write(iv); ms.Write(cipher);
            byte[] mac = HMACSHA256.HashData(macKey, ms.ToArray());
            ms.Write(mac);
            File.WriteAllBytes(outPath, ms.ToArray());
        }

        public static void Decrypt(string inPath, string outPath, string password)
        {
            byte[] all = File.ReadAllBytes(inPath);
            int header = Magic.Length + SaltSize + IvSize;
            if (all.Length < header + Blowfish.BlockSize + MacSize ||
                !all.AsSpan(0, Magic.Length).SequenceEqual(Magic))
                throw new InvalidDataException("Файл не является зашифрованным этой программой.");

            byte[] salt = all[Magic.Length..(Magic.Length + SaltSize)];
            byte[] iv = all[(Magic.Length + SaltSize)..header];
            byte[] cipher = all[header..^MacSize];
            byte[] mac = all[^MacSize..];
            var (encKey, macKey) = DeriveKeys(password, salt);

            // Проверка целостности ДО расшифрования
            byte[] expected = HMACSHA256.HashData(macKey, all[..^MacSize]);
            if (!CryptographicOperations.FixedTimeEquals(mac, expected))
                throw new CryptographicException("Неверный пароль или файл повреждён.");

            File.WriteAllBytes(outPath, new Blowfish(encKey).DecryptCbc(cipher, iv));
        }

        public static string Sha256Hex(string path) =>
            Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)));
    }

    public static class Program
    {
        private static string ReadPassword(string prompt)
        {
            Console.Write(prompt);
            if (Console.IsInputRedirected) return Console.ReadLine() ?? "";

            var sb = new StringBuilder();
            ConsoleKeyInfo key;
            while ((key = Console.ReadKey(true)).Key != ConsoleKey.Enter)
            {
                if (key.Key == ConsoleKey.Backspace && sb.Length > 0) { sb.Length--; Console.Write("\b \b"); }
                else if (!char.IsControl(key.KeyChar)) { sb.Append(key.KeyChar); Console.Write('*'); }
            }
            Console.WriteLine();
            return sb.ToString();
        }

        private static string ReadLine(string prompt, string? def = null)
        {
            Console.Write(def == null ? prompt : $"{prompt} [{def}]: ");
            string s = (Console.ReadLine() ?? "").Trim().Trim('"');
            return s.Length == 0 && def != null ? def : s;
        }

        /// <summary>Проверка реализации по эталонным тестовым векторам Blowfish.</summary>
        private static void SelfTest()
        {
            (string key, string plain, string cipher)[] vectors =
            {
                ("0000000000000000", "0000000000000000", "4EF997456198DD78"),
                ("FFFFFFFFFFFFFFFF", "FFFFFFFFFFFFFFFF", "51866FD5B85ECB8A"),
                ("FEDCBA9876543210", "0123456789ABCDEF", "0ACEAB0FC6A0A28D"),
            };
            foreach (var v in vectors)
            {
                var bf = new Blowfish(Convert.FromHexString(v.key));
                byte[] block = Convert.FromHexString(v.plain);
                bf.EncryptBlock(block, 0);
                string got = Convert.ToHexString(block);
                bf.DecryptBlock(block, 0);
                bool ok = got == v.cipher && Convert.ToHexString(block) == v.plain;
                Console.WriteLine($"Ключ {v.key}, текст {v.plain} -> {got} " + (ok ? "[OK]" : "[ОШИБКА]"));
            }
        }

        public static void Main()
        {
            Console.OutputEncoding = Encoding.UTF8;
            Console.WriteLine("Шифрование файлов .txt алгоритмом Blowfish (CBC, ключ из хэша пароля)");

            while (true)
            {
                Console.WriteLine();
                Console.WriteLine("1 - Зашифровать файл");
                Console.WriteLine("2 - Расшифровать файл");
                Console.WriteLine("3 - Проверка алгоритма по тестовым векторам");
                Console.WriteLine("0 - Выход");
                string choice = ReadLine("Выбор: ");

                try
                {
                    if (choice == "0") return;
                    else if (choice == "3") SelfTest();
                    else if (choice == "1" || choice == "2")
                    {
                        string inPath = ReadLine("Путь к входному файлу: ");
                        if (!File.Exists(inPath)) throw new FileNotFoundException("Файл не найден: " + inPath);

                        string defOut = choice == "1"
                            ? inPath + ".enc"
                            : Path.ChangeExtension(
                                inPath.EndsWith(".enc") ? inPath[..^4] : inPath, null) + "_decrypted.txt";
                        string outPath = ReadLine("Путь к выходному файлу", defOut);

                        string password = ReadPassword("Пароль: ");
                        if (password.Length == 0) throw new ArgumentException("Пароль не может быть пустым.");

                        if (choice == "1")
                        {
                            FileCipher.Encrypt(inPath, outPath, password);
                            Console.WriteLine($"Файл зашифрован: {outPath}");
                            Console.WriteLine($"SHA-256 исходного файла: {FileCipher.Sha256Hex(inPath)}");
                        }
                        else
                        {
                            FileCipher.Decrypt(inPath, outPath, password);
                            Console.WriteLine($"Файл расшифрован: {outPath}");
                            Console.WriteLine($"SHA-256 результата:      {FileCipher.Sha256Hex(outPath)}");
                        }
                    }
                    else Console.WriteLine("Неверный пункт меню.");
                }
                catch (Exception ex)
                {
                    Console.WriteLine("Ошибка: " + ex.Message);
                }
            }
        }
    }
}