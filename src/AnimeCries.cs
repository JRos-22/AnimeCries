// MonMMO anime cries -- extracts per-species cries from YOUR OWN BlackVoices.nds and writes them in the
// exact format MonMMO's bake uses (baked/ui/sound/cries/<dex>.wav: mono, unsigned 8-bit PCM).
// No game audio ships with this project; everything is read from the ROM the user provides.
using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace AnimeCries
{
    public static class Nds
    {
        static uint U32(byte[] b, long o) { return BitConverter.ToUInt32(b, (int)o); }
        static ushort U16(byte[] b, long o) { return BitConverter.ToUInt16(b, (int)o); }

        // Returns the bytes of a file inside the NitroFS, or null if it is not there.
        public static byte[] ReadFile(string romPath, string inner)
        {
            byte[] rom = File.ReadAllBytes(romPath);
            if (rom.Length < 0x200) return null;
            uint fnt = U32(rom, 0x40), fat = U32(rom, 0x48);
            long off = 0; int size = -1;
            Walk(rom, fnt, fat, 0xF000, "", inner, ref off, ref size);
            if (size < 0) return null;
            var buf = new byte[size]; Buffer.BlockCopy(rom, (int)off, buf, 0, size); return buf;
        }

        static void Walk(byte[] rom, uint fnt, uint fat, int dirId, string prefix, string want, ref long off, ref int size)
        {
            long entry = fnt + (dirId & 0xFFF) * 8;
            long sub = fnt + U32(rom, entry);
            int fileId = U16(rom, entry + 4);
            while (size < 0)
            {
                byte len = rom[sub++]; if (len == 0) break;
                bool isDir = (len & 0x80) != 0; int n = len & 0x7F;
                string name = Encoding.ASCII.GetString(rom, (int)sub, n); sub += n;
                if (isDir) { int id = U16(rom, sub); sub += 2; Walk(rom, fnt, fat, id, prefix + name + "/", want, ref off, ref size); }
                else
                {
                    if (prefix + name == want) { uint s = U32(rom, fat + fileId * 8), e = U32(rom, fat + fileId * 8 + 4); off = s; size = (int)(e - s); }
                    fileId++;
                }
            }
        }

        public static string Sha256(string path)
        {
            using (var sha = SHA256.Create()) using (var fs = File.OpenRead(path))
                return BitConverter.ToString(sha.ComputeHash(fs)).Replace("-", "").ToLowerInvariant();
        }
    }

    public class Sdat
    {
        byte[] d; int[] fatOff, fatSize; Dictionary<int, int> waveArcFile = new Dictionary<int, int>();
        static uint U32(byte[] b, long o) { return BitConverter.ToUInt32(b, (int)o); }

        public Sdat(byte[] data)
        {
            d = data;
            if (Encoding.ASCII.GetString(d, 0, 4) != "SDAT") throw new Exception("not an SDAT");
            uint info = U32(d, 0x18), fat = U32(d, 0x20);
            int nFat = (int)U32(d, fat + 8); fatOff = new int[nFat]; fatSize = new int[nFat];
            for (int i = 0; i < nFat; i++) { fatOff[i] = (int)U32(d, fat + 12 + i * 16); fatSize[i] = (int)U32(d, fat + 16 + i * 16); }
            uint rec = info + U32(d, info + 8 + 3 * 4);   // record 3 = wave archives
            int count = (int)U32(d, rec);
            for (int i = 0; i < count; i++) { uint eo = U32(d, rec + 4 + i * 4); if (eo != 0) waveArcFile[i] = (int)(U32(d, info + eo) & 0xFFFFFF); }
        }

        // Black/White index their cry wave archives by national dex number.
        public byte[] CrySwav(int dex)
        {
            int fid; if (!waveArcFile.TryGetValue(dex, out fid) || fid >= fatOff.Length) return null;
            var swar = new byte[fatSize[fid]]; Buffer.BlockCopy(d, fatOff[fid], swar, 0, swar.Length);
            if (swar.Length < 0x44 || Encoding.ASCII.GetString(swar, 0, 4) != "SWAR") return null;
            int n = (int)U32(swar, 0x38), start = (int)U32(swar, 0x3C);
            int end = n > 1 ? (int)U32(swar, 0x40) : swar.Length;
            var body = new byte[end - start]; Buffer.BlockCopy(swar, start, body, 0, body.Length);
            return body;   // SWAV info header (12 bytes) + samples
        }
    }

    public static class Convert
    {
        static readonly int[] IndexTable = { -1, -1, -1, -1, 2, 4, 6, 8, -1, -1, -1, -1, 2, 4, 6, 8 };
        static readonly int[] StepTable = {
            7,8,9,10,11,12,13,14,16,17,19,21,23,25,28,31,34,37,41,45,50,55,60,66,73,80,88,97,107,118,130,143,
            157,173,190,209,230,253,279,307,337,371,408,449,494,544,598,658,724,796,876,963,1060,1166,1282,1411,
            1552,1707,1878,2066,2272,2499,2749,3024,3327,3660,4026,4428,4871,5358,5894,6484,7132,7845,8630,9493,
            10442,11487,12635,13899,15289,16818,18500,20350,22385,24623,27086,29794,32767 };

        // SWAV body -> mono unsigned 8-bit PCM WAV (the format MonMMO's bake writes), native sample rate.
        public static byte[] SwavToWav8(byte[] body, int seed)
        {
            int type = body[0], rate = BitConverter.ToUInt16(body, 2);
            var raw = new byte[body.Length - 12]; Buffer.BlockCopy(body, 12, raw, 0, raw.Length);
            short[] pcm;
            if (type == 0) { pcm = new short[raw.Length]; for (int i = 0; i < raw.Length; i++) pcm[i] = (short)((sbyte)raw[i] << 8); }
            else if (type == 1) { pcm = new short[raw.Length / 2]; for (int i = 0; i < pcm.Length; i++) pcm[i] = BitConverter.ToInt16(raw, i * 2); }
            else pcm = Adpcm(raw);

            var rnd = new Random(seed); int n = pcm.Length;
            var ms = new MemoryStream(); var w = new BinaryWriter(ms);
            w.Write(Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + n + (n & 1)); w.Write(Encoding.ASCII.GetBytes("WAVE"));
            w.Write(Encoding.ASCII.GetBytes("fmt ")); w.Write(16); w.Write((short)1); w.Write((short)1);
            w.Write(rate); w.Write(rate); w.Write((short)1); w.Write((short)8);
            w.Write(Encoding.ASCII.GetBytes("data")); w.Write(n);
            for (int k = 0; k < n; k++) { double s = pcm[k] / 256.0 + (rnd.NextDouble() - rnd.NextDouble()); w.Write((byte)Math.Max(0, Math.Min(255, (int)Math.Round(s) + 128))); }
            if ((n & 1) == 1) w.Write((byte)0);
            return ms.ToArray();
        }

        static short[] Adpcm(byte[] d)
        {
            int pred = BitConverter.ToInt16(d, 0), idx = Math.Min(88, Math.Max(0, (int)BitConverter.ToUInt16(d, 2)));
            var o = new short[(d.Length - 4) * 2]; int k = 0;
            for (int i = 4; i < d.Length; i++) for (int h = 0; h < 2; h++)
            {
                int nib = h == 0 ? d[i] & 0xF : d[i] >> 4, step = StepTable[idx], diff = step >> 3;
                if ((nib & 1) != 0) diff += step >> 2; if ((nib & 2) != 0) diff += step >> 1; if ((nib & 4) != 0) diff += step;
                pred = Math.Max(-32767, Math.Min(32767, pred + ((nib & 8) != 0 ? -diff : diff)));
                idx = Math.Max(0, Math.Min(88, idx + IndexTable[nib])); o[k++] = (short)pred;
            }
            return o;
        }

        // Extract dex first..last into outDir as <dex>.wav. Returns how many were written.
        public static int ExtractAll(string romPath, string outDir, int first, int last)
        {
            var sdatBytes = Nds.ReadFile(romPath, "wb_sound_data.sdat");
            if (sdatBytes == null) throw new Exception("This ROM has no wb_sound_data.sdat -- it is not Pokemon Black/White (BlackVoices).");
            var sdat = new Sdat(sdatBytes); Directory.CreateDirectory(outDir); int ok = 0;
            for (int dex = first; dex <= last; dex++)
            {
                var body = sdat.CrySwav(dex); if (body == null) continue;
                File.WriteAllBytes(Path.Combine(outDir, dex + ".wav"), SwavToWav8(body, dex)); ok++;
            }
            return ok;
        }
    }
}
