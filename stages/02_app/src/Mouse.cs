using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;

namespace MouseNap
{
    public interface IMouse
    {
        /// Game settings (true) or battery saving (false). False if the mouse did not answer (asleep, off, no dongle).
        /// dpi 0 = leave it alone. hz 0 = the usual rate for that state.
        /// turbo: 20K FPS, only together with the game settings.
        bool Apply(bool playing, int dpi, int hz, bool turbo = false);
    }

    public class MouseStatus
    {
        public string Pid;
        public int Profile, Battery, PollingHz, Dpi;
        public int[] Stages;
        public bool Charging, Competitive, Turbo;
    }

    /// One of the settings kept in the mouse itself, as in the Aurora window.
    public class Feature
    {
        public readonly string Name;
        public readonly byte Group, Code; // Code writes; Code + 80 (hex) reads
        public readonly int[] Values;     // what Aurora offers for the Maya X
        Feature(string name, byte group, byte code, params int[] values) { Name = name; Group = group; Code = code; Values = values; }

        public static readonly Feature
            MotionSync = new Feature("Motion Sync", 1, 0x09, 0, 1),
            Ripple = new Feature("Ripple Control", 1, 0x0A, 0, 1),
            AngleSnap = new Feature("Angle Snap", 1, 0x04, 0, 1),
            Lod = new Feature("LOD", 1, 0x08, 7, 10, 20),                       // tenths of a millimetre
            Sleep = new Feature("Sleep Time", 0, 0x07, 10, 30, 60, 300, 600, 1800), // seconds
            Debounce = new Feature("Debounce Time", 0, 0x08, Range(0, 15)),     // milliseconds
            AngleTune = new Feature("Angle Tune", 1, 0x14, Range(-30, 30)),     // degrees
            Turbo = new Feature("20K FPS", 1, 0x13, 0, 1);
        /// The ones that do not depend on the game.
        public static readonly Feature[] Fixed = { MotionSync, Ripple, AngleSnap, Lod, Sleep, Debounce, AngleTune };

        static int[] Range(int from, int to)
        {
            int[] r = new int[to - from + 1];
            for (int i = 0; i < r.Length; i++) r[i] = from + i;
            return r;
        }

        byte Length { get { return (byte)(this == Sleep ? 3 : 2); } }
        public byte[] Question(byte profile) { return Frame.Build(Length, Group, (byte)(Code | 0x80), profile); }

        public byte[] Order(byte profile, int value)
        {
            if (Array.IndexOf(Values, value) < 0) throw new ArgumentException(Name + ": " + value);
            if (this == Sleep) return Frame.Build(Length, Group, Code, profile, (byte)(value >> 8), (byte)value);
            if (this == Lod) value = value < 10 ? value | 0x80 : value / 10;
            return Frame.Build(Length, Group, Code, profile, unchecked((byte)value));
        }

        public int Value(byte[] answer)
        {
            if (this == Sleep) return (answer[8] << 8) + answer[9];
            if (this == Lod) return answer[8] >= 128 ? answer[8] - 128 : answer[8] * 10;
            if (this == AngleTune) return unchecked((sbyte)answer[8]);
            return answer[8];
        }
    }

    /// Byte layout documented in stages/01_protocolo/output/protocolo.md
    public static class Frame
    {
        public const int Size = 65; // report ID (0) + 64 bytes
        public const byte Ok = 0xA1;
        public const byte GetBattery = 0x83, GetProfile = 0x85, GetPolling = 0x80, GetCompetitive = 0x8B, SetCompetitive = 0x0B, SetPolling = 0x00;
        public const byte GetFirmware = 0x81;
        public const int MaxStages = 5, MinDpi = 50, MaxDpi = 30000, DpiStep = 50;
        public const byte GetStage = 0x82, SetStage = 0x02, GetStages = 0x81, SetStages = 0x01;

        public static byte[] Build(byte length, byte group, byte command, params byte[] args)
        {
            byte[] f = new byte[Size];
            f[3] = 2; // target: the mouse, not the dongle
            f[4] = length;
            f[5] = group;
            f[6] = command;
            Array.Copy(args, 0, f, 7, args.Length);
            return f;
        }

        public static bool IsAnswerTo(byte[] request, byte[] answer)
        {
            return answer[1] == Ok && answer[6] == request[6];
        }

        /// The rates Aurora offers for the Maya X with the 8K dongle, and with the 1K dongle or the cable.
        public static readonly int[] Fast = { 500, 1000, 2000, 4000, 8000 }, Slow = { 125, 250, 500, 1000 };

        /// The closest rate this connection has, without going over the one asked for.
        public static int Supported(string pid, int hz)
        {
            int[] rates = pid == "001E" ? Fast : Slow;
            int best = rates[0];
            foreach (int r in rates) if (r <= hz) best = r;
            return best;
        }

        /// 0 when the mouse has no such rate.
        public static byte PollingCode(int hz)
        {
            foreach (byte code in new byte[] { 8, 4, 2, 1, 32, 64, 128 })
                if (PollingHz(code) == hz) return code;
            return 0;
        }

        /// Aurora's own sum: 0.0.0.19 = 19. The 20K FPS mode needs 16.
        public static int Firmware(byte[] answer) { return answer[7] * 10000 + answer[8] * 1000 + answer[9] * 100 + answer[10]; }
        public static bool HasTurbo(int firmware) { return firmware >= 16; }

        /// The stage table (X and Y, 2 bytes each) with stage i changed to dpi; i = count adds one; dpi 0 removes it.
        public static byte[] EditStages(byte[] answer, int i, int dpi)
        {
            List<byte> t = new List<byte>();
            int count = Stages(answer).Length;
            for (int k = 0; k < 4 * count; k++) t.Add(answer[9 + k]);
            if (i == count) t.AddRange(new byte[4]);
            if (dpi == 0) { t.RemoveRange(4 * i, 4); return t.ToArray(); }
            bool split = t[4 * i] != t[4 * i + 2] || t[4 * i + 1] != t[4 * i + 3]; // Y set apart in Aurora: leave it
            t[4 * i] = (byte)(dpi >> 8);
            t[4 * i + 1] = (byte)dpi;
            if (!split) { t[4 * i + 2] = t[4 * i]; t[4 * i + 3] = t[4 * i + 1]; }
            return t.ToArray();
        }

        /// X value of each DPI stage in a GetStages answer (each stage is X and Y, 2 bytes each).
        public static int[] Stages(byte[] answer)
        {
            int[] dpi = new int[Math.Min((int)answer[8], 6)];
            for (int i = 0; i < dpi.Length; i++) dpi[i] = (answer[9 + 4 * i] << 8) + answer[10 + 4 * i];
            return dpi;
        }

        public static int PollingHz(byte code)
        {
            switch (code)
            {
                case 8: return 125;
                case 4: return 250;
                case 2: return 500;
                case 1:
                case 16: return 1000;
                case 32: return 2000;
                case 64: return 4000;
                case 128: return 8000;
                default: return 0;
            }
        }
    }

    public class LamzuMouse : IMouse
    {
        // Maya X: 8K dongle, 1K dongle, cable
        static readonly string[] Ids = { "vid_373e&pid_001e", "vid_373e&pid_001d", "vid_373e&pid_001c" };
        readonly object gate = new object();
        volatile int gameHz, idleHz; // 0 = leave the polling rate alone

        public LamzuMouse(Config config) { SetUsual(config); }

        public void SetUsual(Config config)
        {
            gameHz = config.GameHz;
            idleHz = config.IdleHz;
        }

        /// Set when a requested DPI is not one of the stages saved in the mouse.
        public volatile string Warning;
        /// DPI values saved in the mouse, as of the last time it answered.
        public volatile int[] KnownStages = new int[0];
        /// Polling rate confirmed by the mouse in the last change; 0 = the app is leaving it alone.
        public volatile int CurrentHz;
        /// 20K FPS confirmed by the mouse in the last change.
        public volatile bool CurrentTurbo;
        /// 0 until the mouse answers.
        public volatile int Firmware;

        public bool SetDpi(int dpi)
        {
            return WithMouse(delegate(IntPtr h, string pid) { return SwitchDpi(h, Profile(h), dpi); });
        }

        // Same thing as the DPI button: picks a stage, never changes the values the owner saved.
        bool SwitchDpi(IntPtr h, byte profile, int dpi)
        {
            byte[] table = Ask(h, Frame.Build(10, 1, Frame.GetStages, profile, 6));
            int[] stages = Frame.Stages(table);
            KnownStages = stages;
            int index = Array.IndexOf(stages, dpi);
            if (index < 0)
            {
                Warning = "DPI " + dpi + " nao esta entre os estagios do mouse (" + string.Join(", ", stages) + "); crie-o no Aurora";
                return true; // retrying would not help
            }
            Warning = null;
            byte stage = (byte)(index + 1);
            if (ReadStage(h, profile) == stage) return true;
            Ask(h, Frame.Build(2, 1, Frame.SetStage, profile, stage));
            // Aurora always sends the same table back after switching
            byte[] same = new byte[4 * stages.Length];
            Array.Copy(table, 9, same, 0, same.Length);
            WriteStages(h, profile, same);
            return ReadStage(h, profile) == stage;
        }

        static void WriteStages(IntPtr h, byte profile, byte[] table)
        {
            byte[] args = new byte[2 + table.Length];
            args[0] = profile;
            args[1] = (byte)(table.Length / 4);
            table.CopyTo(args, 2);
            Ask(h, Frame.Build(26, 1, Frame.SetStages, args));
        }

        /// Changes stage i, adds one (i = how many there are) or removes it (dpi 0). was: the stages the owner was looking at.
        public bool EditStage(int[] was, int i, int dpi)
        {
            if (dpi != 0 && (dpi < Frame.MinDpi || dpi > Frame.MaxDpi || dpi % Frame.DpiStep != 0)) return false;
            if (i < 0 || i > was.Length || (dpi == 0 ? i == was.Length || was.Length < 2 : i >= Frame.MaxStages)) return false;
            return WithMouse(delegate(IntPtr h, string pid)
            {
                byte profile = Profile(h);
                byte[] table = Ask(h, Frame.Build(10, 1, Frame.GetStages, profile, 6));
                int[] now = Frame.Stages(table);
                KnownStages = now;
                if (string.Join(",", now) != string.Join(",", was)) return false; // changed elsewhere meanwhile
                int active = ReadStage(h, profile);
                if (dpi == 0 && active > 1 && active > i) Ask(h, Frame.Build(2, 1, Frame.SetStage, profile, (byte)(active - 1)));
                byte[] wanted = Frame.EditStages(table, i, dpi);
                WriteStages(h, profile, wanted);
                byte[] back = Ask(h, Frame.Build(10, 1, Frame.GetStages, profile, 6));
                KnownStages = Frame.Stages(back);
                if (back[8] != wanted.Length / 4) return false;
                for (int k = 0; k < wanted.Length; k++) if (back[9 + k] != wanted[k]) return false;
                return true;
            });
        }

        /// Every setting kept in the mouse, or null if it did not answer.
        public Dictionary<Feature, int> ReadFeatures()
        {
            Dictionary<Feature, int> all = null;
            WithMouse(delegate(IntPtr h, string pid)
            {
                byte profile = Profile(h);
                Dictionary<Feature, int> r = new Dictionary<Feature, int>();
                foreach (Feature f in Feature.Fixed) r[f] = f.Value(Ask(h, f.Question(profile)));
                KnownStages = Frame.Stages(Ask(h, Frame.Build(10, 1, Frame.GetStages, profile, 6)));
                all = r;
                return true;
            });
            return all;
        }

        public bool SetFeature(Feature f, int value)
        {
            return WithMouse(delegate(IntPtr h, string pid) { return Write(h, Profile(h), f, value); });
        }

        /// Writes only if it differs, and reads it back.
        static bool Write(IntPtr h, byte profile, Feature f, int value)
        {
            if (f.Value(Ask(h, f.Question(profile))) == value) return true;
            Ask(h, f.Order(profile, value));
            return f.Value(Ask(h, f.Question(profile))) == value;
        }

        static byte ReadStage(IntPtr h, byte profile)
        {
            return Ask(h, Frame.Build(2, 1, Frame.GetStage, profile))[8];
        }

        public bool Apply(bool playing, int dpi, int hz, bool turbo = false)
        {
            if (hz == 0) hz = playing ? gameHz : idleHz;
            return WithMouse(delegate(IntPtr h, string pid)
            {
                byte profile = Profile(h);
                if (dpi != 0 && !SwitchDpi(h, profile, dpi)) return false;
                // write only what differs: the settings live in the mouse's flash
                int rate = hz == 0 ? 0 : Frame.Supported(pid, hz);
                if (rate != 0 && ReadPolling(h, profile) != rate)
                {
                    Ask(h, Frame.Build(2, 1, Frame.SetPolling, profile, Frame.PollingCode(rate)));
                    if (ReadPolling(h, profile) != rate) return false;
                }
                CurrentHz = rate;
                if (ReadCompetitive(h, profile) != playing)
                {
                    Ask(h, Frame.Build(2, 1, Frame.SetCompetitive, profile, (byte)(playing ? 1 : 0)));
                    if (ReadCompetitive(h, profile) != playing) return false;
                }
                Firmware = ReadFirmware(h);
                CurrentTurbo = false;
                if (!Frame.HasTurbo(Firmware)) return true;
                // like Aurora: only after the competitive mode is on, and never left on without it
                bool want = playing && turbo;
                if (!Write(h, profile, Feature.Turbo, want ? 1 : 0)) return false;
                CurrentTurbo = want;
                return true;
            });
        }

        static int ReadFirmware(IntPtr h) { return Frame.Firmware(Ask(h, Frame.Build(16, 0, Frame.GetFirmware))); }

        static int ReadPolling(IntPtr h, byte profile)
        {
            return Frame.PollingHz(Ask(h, Frame.Build(2, 1, Frame.GetPolling, profile))[8]);
        }

        public MouseStatus Read()
        {
            MouseStatus s = null;
            WithMouse(delegate(IntPtr h, string pid)
            {
                MouseStatus r = new MouseStatus();
                r.Pid = pid;
                r.Profile = Profile(h);
                byte[] b = Ask(h, Frame.Build(2, 0, Frame.GetBattery));
                r.Charging = b[7] == 1;
                r.Battery = b[8];
                r.PollingHz = ReadPolling(h, (byte)r.Profile);
                r.Competitive = ReadCompetitive(h, (byte)r.Profile);
                Firmware = ReadFirmware(h);
                r.Turbo = Frame.HasTurbo(Firmware) && Feature.Turbo.Value(Ask(h, Feature.Turbo.Question((byte)r.Profile))) == 1;
                r.Stages = Frame.Stages(Ask(h, Frame.Build(10, 1, Frame.GetStages, (byte)r.Profile, 6)));
                int stage = ReadStage(h, (byte)r.Profile);
                if (stage >= 1 && stage <= r.Stages.Length) r.Dpi = r.Stages[stage - 1];
                s = r;
                return true;
            });
            return s;
        }

        /// {percent, charging} or null if the mouse did not answer.
        public int[] ReadBattery()
        {
            int[] r = null;
            WithMouse(delegate(IntPtr h, string pid)
            {
                byte[] b = Ask(h, Frame.Build(2, 0, Frame.GetBattery));
                r = new int[] { b[8], b[7] == 1 ? 1 : 0 };
                return true;
            });
            return r;
        }

        static byte Profile(IntPtr h)
        {
            byte p = Ask(h, Frame.Build(1, 0, Frame.GetProfile))[7];
            if (p == 0) throw new TimeoutException("perfil invalido");
            return p;
        }

        static bool ReadCompetitive(IntPtr h, byte profile)
        {
            return Ask(h, Frame.Build(2, 1, Frame.GetCompetitive, profile))[8] == 1;
        }

        delegate bool Work(IntPtr handle, string pid);

        bool WithMouse(Work work)
        {
            lock (gate)
            {
                foreach (KeyValuePair<string, string> d in Find())
                {
                    IntPtr h = Native.CreateFile(d.Key, 0xC0000000, 3, IntPtr.Zero, 3, 0, IntPtr.Zero);
                    if (h == Native.Invalid) continue;
                    try { if (work(h, d.Value)) return true; }
                    catch (TimeoutException) { } // this connection is idle: try the next one
                    finally { Native.CloseHandle(h); }
                }
                return false;
            }
        }

        static byte[] Ask(IntPtr h, byte[] request)
        {
            for (int attempt = 0; attempt < 4; attempt++)
            {
                if (!Native.HidD_SetFeature(h, request, Frame.Size)) break;
                for (int i = 0; i < 15; i++)
                {
                    Thread.Sleep(15);
                    byte[] answer = new byte[Frame.Size];
                    if (!Native.HidD_GetFeature(h, answer, Frame.Size)) break;
                    if (Frame.IsAnswerTo(request, answer)) return answer;
                    if (answer[1] > Frame.Ok) break; // refused: send again
                }
            }
            throw new TimeoutException("o mouse nao respondeu");
        }

        /// Path and PID of every configuration interface present, 8K dongle first.
        static List<KeyValuePair<string, string>> Find()
        {
            List<KeyValuePair<string, string>> found = new List<KeyValuePair<string, string>>();
            Guid hid;
            Native.HidD_GetHidGuid(out hid);
            IntPtr set = Native.SetupDiGetClassDevs(ref hid, null, IntPtr.Zero, 0x12);
            if (set == Native.Invalid) return found;
            try
            {
                Native.InterfaceData data = new Native.InterfaceData();
                data.Size = Marshal.SizeOf(typeof(Native.InterfaceData));
                for (int i = 0; Native.SetupDiEnumDeviceInterfaces(set, IntPtr.Zero, ref hid, i, ref data); i++)
                {
                    IntPtr buffer = Marshal.AllocHGlobal(2048);
                    try
                    {
                        Marshal.WriteInt32(buffer, IntPtr.Size == 8 ? 8 : 6);
                        if (!Native.SetupDiGetDeviceInterfaceDetail(set, ref data, buffer, 2048, IntPtr.Zero, IntPtr.Zero)) continue;
                        string path = Marshal.PtrToStringUni(new IntPtr(buffer.ToInt64() + 4));
                        foreach (string id in Ids)
                            if (path.IndexOf(id, StringComparison.OrdinalIgnoreCase) >= 0 && FeatureLength(path) == Frame.Size)
                                found.Add(new KeyValuePair<string, string>(path, id.Substring(id.Length - 4).ToUpperInvariant()));
                    }
                    finally { Marshal.FreeHGlobal(buffer); }
                }
            }
            finally { Native.SetupDiDestroyDeviceInfoList(set); }
            found.Sort(delegate(KeyValuePair<string, string> a, KeyValuePair<string, string> b) { return string.CompareOrdinal(b.Value, a.Value); });
            return found;
        }

        static int FeatureLength(string path)
        {
            IntPtr h = Native.CreateFile(path, 0, 3, IntPtr.Zero, 3, 0, IntPtr.Zero);
            if (h == Native.Invalid) return 0;
            IntPtr parsed;
            try
            {
                if (!Native.HidD_GetPreparsedData(h, out parsed)) return 0;
                ushort[] caps = new ushort[32];
                Native.HidP_GetCaps(parsed, caps);
                Native.HidD_FreePreparsedData(parsed);
                return caps[4];
            }
            finally { Native.CloseHandle(h); }
        }

        static class Native
        {
            public static readonly IntPtr Invalid = new IntPtr(-1);

            [StructLayout(LayoutKind.Sequential)]
            public struct InterfaceData { public int Size; public Guid Class; public int Flags; public IntPtr Reserved; }

            [DllImport("kernel32.dll", CharSet = CharSet.Unicode, EntryPoint = "CreateFileW")]
            public static extern IntPtr CreateFile(string path, uint access, uint share, IntPtr sec, uint mode, uint flags, IntPtr template);
            [DllImport("kernel32.dll")]
            public static extern bool CloseHandle(IntPtr h);
            [DllImport("hid.dll")]
            public static extern void HidD_GetHidGuid(out Guid g);
            [DllImport("hid.dll")]
            [return: MarshalAs(UnmanagedType.U1)]
            public static extern bool HidD_SetFeature(IntPtr h, byte[] b, int size);
            [DllImport("hid.dll")]
            [return: MarshalAs(UnmanagedType.U1)]
            public static extern bool HidD_GetFeature(IntPtr h, [In, Out] byte[] b, int size);
            [DllImport("hid.dll")]
            [return: MarshalAs(UnmanagedType.U1)]
            public static extern bool HidD_GetPreparsedData(IntPtr h, out IntPtr p);
            [DllImport("hid.dll")]
            [return: MarshalAs(UnmanagedType.U1)]
            public static extern bool HidD_FreePreparsedData(IntPtr p);
            [DllImport("hid.dll")]
            public static extern int HidP_GetCaps(IntPtr p, [Out] ushort[] caps);
            [DllImport("setupapi.dll", CharSet = CharSet.Unicode, EntryPoint = "SetupDiGetClassDevsW")]
            public static extern IntPtr SetupDiGetClassDevs(ref Guid g, string e, IntPtr hwnd, int flags);
            [DllImport("setupapi.dll")]
            public static extern bool SetupDiEnumDeviceInterfaces(IntPtr set, IntPtr dev, ref Guid g, int i, ref InterfaceData d);
            [DllImport("setupapi.dll", CharSet = CharSet.Unicode, EntryPoint = "SetupDiGetDeviceInterfaceDetailW")]
            public static extern bool SetupDiGetDeviceInterfaceDetail(IntPtr set, ref InterfaceData d, IntPtr detail, int size, IntPtr need, IntPtr info);
            [DllImport("setupapi.dll")]
            public static extern bool SetupDiDestroyDeviceInfoList(IntPtr set);
        }
    }
}
