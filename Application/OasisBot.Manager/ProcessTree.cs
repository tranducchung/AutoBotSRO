using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;

namespace RSBot.Manager;

internal static class ProcessTree
{
    private const uint SnapshotProcesses = 0x00000002;

    /// <summary>
    ///     Kills the named descendants of a process. Also works after the parent has exited.
    /// </summary>
    public static void KillDescendants(int rootId, DateTime rootStartTimeUtc, ICollection<string> executableNames)
    {
        foreach (var id in FindDescendants(rootId, executableNames))
        {
            try
            {
                using var process = Process.GetProcessById(id);

                // An older process only shares the parent id because Windows reused it.
                if (process.StartTime.ToUniversalTime() >= rootStartTimeUtc)
                    process.Kill();
            }
            catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or Win32Exception) { }
        }
    }

    public static List<int> FindDescendants(int rootId, ICollection<string> executableNames)
    {
        var found = new List<int>();
        var children = Snapshot().ToLookup(entry => (int)entry.th32ParentProcessID);
        var pending = new Queue<int>([rootId]);
        var visited = new HashSet<int> { rootId };

        while (pending.Count > 0)
        {
            foreach (var entry in children[pending.Dequeue()])
            {
                var id = (int)entry.th32ProcessID;
                if (!visited.Add(id))
                    continue;

                pending.Enqueue(id);

                if (executableNames.Contains(entry.szExeFile, StringComparer.OrdinalIgnoreCase))
                    found.Add(id);
            }
        }

        return found;
    }

    private static List<ProcessEntry> Snapshot()
    {
        var entries = new List<ProcessEntry>();
        var snapshot = CreateToolhelp32Snapshot(SnapshotProcesses, 0);
        if (snapshot == new IntPtr(-1))
            return entries;

        try
        {
            var entry = new ProcessEntry { dwSize = (uint)Marshal.SizeOf<ProcessEntry>() };
            for (var found = Process32First(snapshot, ref entry); found; found = Process32Next(snapshot, ref entry))
                entries.Add(entry);
        }
        finally
        {
            CloseHandle(snapshot);
        }

        return entries;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct ProcessEntry
    {
        public uint dwSize;
        public uint cntUsage;
        public uint th32ProcessID;
        public IntPtr th32DefaultHeapID;
        public uint th32ModuleID;
        public uint cntThreads;
        public uint th32ParentProcessID;
        public int pcPriClassBase;
        public uint dwFlags;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
        public string szExeFile;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr CreateToolhelp32Snapshot(uint flags, uint processId);

    [DllImport("kernel32.dll", EntryPoint = "Process32FirstW", CharSet = CharSet.Unicode)]
    private static extern bool Process32First(IntPtr snapshot, ref ProcessEntry entry);

    [DllImport("kernel32.dll", EntryPoint = "Process32NextW", CharSet = CharSet.Unicode)]
    private static extern bool Process32Next(IntPtr snapshot, ref ProcessEntry entry);

    [DllImport("kernel32.dll")]
    private static extern bool CloseHandle(IntPtr handle);
}
