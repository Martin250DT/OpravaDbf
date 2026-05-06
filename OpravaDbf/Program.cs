using System;
using System.IO;

namespace OpravaDbf
{
    internal static class Program
    {
        private const int RecordCountOffset = 4;
        private const int LastUpdateOffset = 1;
        private const byte DbfEofMarker = 0x1A;

        private static int Main(string[] args)
        {
            Console.OutputEncoding = System.Text.Encoding.UTF8;

            if (args.Length != 2)
            {
                PrintUsage();
                return 2;
            }

            try
            {
                var damagedPath = Path.GetFullPath(args[0]);
                var emptyTemplatePath = Path.GetFullPath(args[1]);

                ValidateInputFile(damagedPath, "Poškodený DBF súbor");
                ValidateInputFile(emptyTemplatePath, "Prázdny nepoškodený DBF súbor");

                var templateBytes = File.ReadAllBytes(emptyTemplatePath);
                var templateHeader = DbfHeader.Read(templateBytes, emptyTemplatePath);
                templateHeader.ValidateTemplateIsEmpty();

                var damagedBytes = File.ReadAllBytes(damagedPath);
                if (damagedBytes.Length < templateHeader.HeaderLength)
                {
                    throw new InvalidOperationException(
                        "Poškodený DBF súbor je kratší ako hlavička vzorového súboru. " +
                        "Nie je možné bezpečne zachovať dátové záznamy.");
                }

                var recordCount = CalculateRecordCount(damagedBytes, templateHeader);
                var backupPath = CreateBackup(damagedPath);

                RepairHeader(damagedBytes, templateBytes, templateHeader.HeaderLength, recordCount);
                WriteAtomically(damagedPath, damagedBytes);

                Console.WriteLine("Oprava bola dokončená.");
                Console.WriteLine("Opravený súbor: {0}", damagedPath);
                Console.WriteLine("Záloha pôvodného súboru: {0}", backupPath);
                Console.WriteLine("Použitá dĺžka hlavičky: {0} bajtov", templateHeader.HeaderLength);
                Console.WriteLine("Použitá dĺžka záznamu: {0} bajtov", templateHeader.RecordLength);
                Console.WriteLine("Zapísaný počet záznamov: {0}", recordCount);

                return 0;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("Chyba: {0}", ex.Message);
                return 1;
            }
        }

        private static void PrintUsage()
        {
            Console.WriteLine("OpravaDbf - oprava hlavičky Visual FoxPro DBF tabuľky");
            Console.WriteLine();
            Console.WriteLine("Použitie:");
            Console.WriteLine("  OpravaDbf.exe <poskodeny.dbf> <prazdny_neposkodeny.dbf>");
            Console.WriteLine();
            Console.WriteLine("Parametre:");
            Console.WriteLine("  <poskodeny.dbf>            DBF súbor, ktorý nie je možné otvoriť vo VFP.");
            Console.WriteLine("  <prazdny_neposkodeny.dbf>  Prázdna tabuľka s rovnakou štruktúrou polí.");
            Console.WriteLine();
            Console.WriteLine("Program pred zápisom vytvorí zálohu pôvodného poškodeného súboru.");
        }

        private static void ValidateInputFile(string path, string description)
        {
            if (!File.Exists(path))
            {
                throw new FileNotFoundException(description + " neexistuje.", path);
            }

            var attributes = File.GetAttributes(path);
            if ((attributes & FileAttributes.Directory) == FileAttributes.Directory)
            {
                throw new InvalidOperationException(description + " musí byť súbor, nie adresár.");
            }
        }

        private static uint CalculateRecordCount(byte[] damagedBytes, DbfHeader templateHeader)
        {
            var dataLength = damagedBytes.LongLength - templateHeader.HeaderLength;
            if (dataLength > 0 && damagedBytes[damagedBytes.Length - 1] == DbfEofMarker)
            {
                dataLength--;
            }

            var fullRecords = dataLength / templateHeader.RecordLength;
            var remainder = dataLength % templateHeader.RecordLength;

            if (remainder != 0)
            {
                Console.Error.WriteLine(
                    "Upozornenie: dátová časť má {0} nadbytočných bajtov, ktoré netvoria celý záznam.",
                    remainder);
            }

            if (fullRecords > uint.MaxValue)
            {
                throw new InvalidOperationException("Vypočítaný počet záznamov prekračuje limit DBF hlavičky.");
            }

            return (uint)fullRecords;
        }

        private static string CreateBackup(string damagedPath)
        {
            var directory = Path.GetDirectoryName(damagedPath) ?? string.Empty;
            var fileName = Path.GetFileName(damagedPath);
            var timestamp = DateTime.Now.ToString("yyyyMMddHHmmss");
            var backupPath = Path.Combine(directory, fileName + ".bak." + timestamp);
            var index = 1;

            while (File.Exists(backupPath))
            {
                backupPath = Path.Combine(directory, fileName + ".bak." + timestamp + "." + index);
                index++;
            }

            File.Copy(damagedPath, backupPath, false);
            return backupPath;
        }

        private static void RepairHeader(byte[] damagedBytes, byte[] templateBytes, ushort headerLength, uint recordCount)
        {
            Buffer.BlockCopy(templateBytes, 0, damagedBytes, 0, headerLength);
            WriteUInt32LittleEndian(damagedBytes, RecordCountOffset, recordCount);
            WriteLastUpdateDate(damagedBytes, DateTime.Today);
        }

        private static void WriteAtomically(string path, byte[] bytes)
        {
            var directory = Path.GetDirectoryName(path) ?? string.Empty;
            var tempPath = Path.Combine(directory, Path.GetFileName(path) + ".tmp");

            File.WriteAllBytes(tempPath, bytes);
            if (File.Exists(path))
            {
                File.Delete(path);
            }

            File.Move(tempPath, path);
        }

        private static ushort ReadUInt16LittleEndian(byte[] bytes, int offset)
        {
            return (ushort)(bytes[offset] | (bytes[offset + 1] << 8));
        }

        private static uint ReadUInt32LittleEndian(byte[] bytes, int offset)
        {
            return (uint)(bytes[offset]
                | (bytes[offset + 1] << 8)
                | (bytes[offset + 2] << 16)
                | (bytes[offset + 3] << 24));
        }

        private static void WriteUInt32LittleEndian(byte[] bytes, int offset, uint value)
        {
            bytes[offset] = (byte)(value & 0xFF);
            bytes[offset + 1] = (byte)((value >> 8) & 0xFF);
            bytes[offset + 2] = (byte)((value >> 16) & 0xFF);
            bytes[offset + 3] = (byte)((value >> 24) & 0xFF);
        }

        private static void WriteLastUpdateDate(byte[] bytes, DateTime date)
        {
            bytes[LastUpdateOffset] = (byte)(date.Year - 1900);
            bytes[LastUpdateOffset + 1] = (byte)date.Month;
            bytes[LastUpdateOffset + 2] = (byte)date.Day;
        }

        private sealed class DbfHeader
        {
            private DbfHeader(string path, uint recordCount, ushort headerLength, ushort recordLength)
            {
                Path = path;
                RecordCount = recordCount;
                HeaderLength = headerLength;
                RecordLength = recordLength;
            }

            public string Path { get; private set; }

            public uint RecordCount { get; private set; }

            public ushort HeaderLength { get; private set; }

            public ushort RecordLength { get; private set; }

            public static DbfHeader Read(byte[] bytes, string path)
            {
                if (bytes.Length < 32)
                {
                    throw new InvalidOperationException("DBF súbor " + path + " je príliš krátky na platnú hlavičku.");
                }

                var recordCount = ReadUInt32LittleEndian(bytes, 4);
                var headerLength = ReadUInt16LittleEndian(bytes, 8);
                var recordLength = ReadUInt16LittleEndian(bytes, 10);

                if (headerLength < 33 || headerLength > bytes.Length)
                {
                    throw new InvalidOperationException("DBF súbor " + path + " má neplatnú dĺžku hlavičky.");
                }

                if (recordLength == 0)
                {
                    throw new InvalidOperationException("DBF súbor " + path + " má neplatnú dĺžku záznamu.");
                }

                if (bytes[headerLength - 1] != 0x0D)
                {
                    Console.Error.WriteLine(
                        "Upozornenie: hlavička vzorového súboru nekončí štandardným terminátorom 0x0D.");
                }

                return new DbfHeader(path, recordCount, headerLength, recordLength);
            }

            public void ValidateTemplateIsEmpty()
            {
                if (RecordCount != 0)
                {
                    throw new InvalidOperationException(
                        "Vzorový DBF súbor musí byť prázdny. Súbor " + Path + " má v hlavičke počet záznamov " + RecordCount + ".");
                }
            }
        }
    }
}
