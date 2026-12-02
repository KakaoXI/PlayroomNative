// Starts the game with its console output written straight to a log file, without a console window and without a
// shell in between: the file handle is given to the game as its standard output and error (CreateProcess with
// STARTF_USESTDHANDLES), so the game keeps logging after the launcher closes. License: GPL-2.0-only (see LICENSE).
using System;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace PlayroomNative
{
    static class HostProcess
    {
        [StructLayout(LayoutKind.Sequential)]
        struct SecurityAttributes
        {
            public int Length;
            public IntPtr Descriptor;
            public bool Inherit;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct StartupInfo
        {
            public int Size;
            public string Reserved, Desktop, Title;
            public int X, Y, Width, Height, CharsX, CharsY, FillAttribute, Flags;
            public short ShowWindow, Reserved2;
            public IntPtr Reserved3, StdInput, StdOutput, StdError;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct ProcessInformation
        {
            public IntPtr Process, Thread;
            public int ProcessId, ThreadId;
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern SafeFileHandle CreateFileW(string name, uint access, uint share, ref SecurityAttributes security, uint creation, uint flags, IntPtr template);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern bool CreateProcessW(string application, StringBuilder commandLine, IntPtr processSecurity, IntPtr threadSecurity,
            bool inheritHandles, uint flags, IntPtr environment, string directory, ref StartupInfo startup, out ProcessInformation information);

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool CloseHandle(IntPtr handle);

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool GetExitCodeProcess(IntPtr process, out uint code);

        const uint GenericWrite = 0x40000000, ShareAll = 0x7, CreateAlways = 2, NormalFile = 0x80;
        const int UseStdHandles = 0x100;
        const uint NoWindow = 0x08000000, UnicodeEnvironment = 0x400;

        public static Process Start(string executable, string directory, IDictionary<string, string> environment, string logPath)
        {
            var security = new SecurityAttributes { Length = Marshal.SizeOf(typeof(SecurityAttributes)), Inherit = true };
            using (var log = CreateFileW(logPath, GenericWrite, ShareAll, ref security, CreateAlways, NormalFile, IntPtr.Zero))
            {
                if (log.IsInvalid) throw new Win32Exception(Marshal.GetLastWin32Error(), "cannot write " + logPath);
                var startup = new StartupInfo { Size = Marshal.SizeOf(typeof(StartupInfo)), Flags = UseStdHandles };
                startup.StdOutput = startup.StdError = log.DangerousGetHandle();
                var block = Marshal.StringToHGlobalUni(EnvironmentBlock(environment));
                try
                {
                    ProcessInformation information;
                    if (!CreateProcessW(executable, new StringBuilder("\"" + executable + "\""), IntPtr.Zero, IntPtr.Zero, true,
                            NoWindow | UnicodeEnvironment, block, directory, ref startup, out information))
                        throw new Win32Exception(Marshal.GetLastWin32Error(), "cannot start " + executable);
                    CloseHandle(information.Thread);
                    try
                    {
                        var process = Process.GetProcessById(information.ProcessId);
                        var handle = process.Handle;   // keeps the exit code readable after the game ends
                        return process;
                    }
                    catch (ArgumentException)
                    {
                        uint code;
                        GetExitCodeProcess(information.Process, out code);
                        throw new InvalidOperationException(Game.ExitMessage(unchecked((int)code)) ?? "The game closed as soon as it started.");
                    }
                    finally { CloseHandle(information.Process); }
                }
                finally { Marshal.FreeHGlobal(block); }
            }
        }

        // This launcher's environment with the game's settings over it, as Windows wants it: NAME=value pairs sorted by
        // name, each ending with a null character, and one more null at the end.
        static string EnvironmentBlock(IDictionary<string, string> overrides)
        {
            var values = new SortedDictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (DictionaryEntry entry in System.Environment.GetEnvironmentVariables()) values[(string)entry.Key] = (string)entry.Value;
            foreach (var pair in overrides) values[pair.Key] = pair.Value;
            var text = new StringBuilder();
            foreach (var pair in values.Where(p => p.Key.Length != 0 && p.Key.IndexOf('=') < 0)) text.Append(pair.Key).Append('=').Append(pair.Value).Append('\0');
            return text.Append('\0').ToString();
        }
    }
}
