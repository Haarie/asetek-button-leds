// RaceHubLedPatcher: lets RaceHub skip wheel LEDs that the AsetekButtonLeds SimHub plugin owns.
//
// What it changes: in SteeringWheelCommunicationService.SetAllLedColorsOnWheel, right after RaceHub
// reads an LED's index, one call is added: AsetekLedFilter.LedFilter.Map(index). For LEDs listed in
// %APPDATA%\Asetek SimSports\RaceHub\SkipLeds.txt it returns -1, so RaceHub writes slot number 0
// ("unused") and the wheel ignores that LED. Nothing else in RaceHub changes.
//
// Usage (close RaceHub first, run as administrator):
//   RaceHubLedPatcher.exe            patch the default RaceHub install
//   RaceHubLedPatcher.exe --restore  put the original Assembly-CSharp.dll back
//   RaceHubLedPatcher.exe <path to Assembly-CSharp.dll> [--restore]
// Options used by the SimHub plugin's Patch / Restore buttons:
//   --close-racehub   close RaceHub first (it locks its DLLs while running)
//   --log <file>      also write the messages to this file
//
// Safe to run twice; it detects an already patched DLL. Re-run after every RaceHub update.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using Mono.Cecil;
using Mono.Cecil.Cil;

static class Program
{
    const string DefaultPath = @"C:\Program Files\Asetek SimSports\RaceHub™\Application Folder\Build\RaceHub™_Data\Managed\Assembly-CSharp.dll";
    const string TypeName = "Race_Hub_Scripts.Services.SteeringWheel.SteeringWheelCommunicationService";
    const string MethodName = "SetAllLedColorsOnWheel";

    static string _logFile;

    static int Main(string[] args)
    {
        try
        {
            bool restore = false, closeRaceHub = false;
            string target = null;
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "--restore") restore = true;
                else if (args[i] == "--close-racehub") closeRaceHub = true;
                else if (args[i] == "--log" && i + 1 < args.Length) _logFile = args[++i];
                else if (!args[i].StartsWith("--")) target = args[i];
            }
            target = target ?? DefaultPath;
            if (closeRaceHub) CloseRaceHub(target);
            string exeDir = AppDomain.CurrentDomain.BaseDirectory;
            string managedDir = Path.GetDirectoryName(Path.GetFullPath(target));
            string backup = target + ".orig";

            if (!File.Exists(target)) return Fail("Assembly-CSharp.dll not found: " + target);

            if (restore)
            {
                if (!File.Exists(backup)) return Fail("No backup found (" + backup + "). Reinstall RaceHub to restore.");
                File.Copy(backup, target, true);
                Say("Restored the original RaceHub. (AsetekLedFilter.dll can stay; it is unused now.)");
                return 0;
            }

            var resolver = new DefaultAssemblyResolver();
            resolver.AddSearchDirectory(managedDir);
            resolver.AddSearchDirectory(exeDir);
            var rp = new ReaderParameters { AssemblyResolver = resolver };

            // Read from memory so the file can be overwritten afterwards.
            var asm = AssemblyDefinition.ReadAssembly(new MemoryStream(File.ReadAllBytes(target)), rp);
            var module = asm.MainModule;

            if (module.AssemblyReferences.Any(r => r.Name == "AsetekLedFilter"))
            {
                CopyFilter(exeDir, managedDir);
                Say("RaceHub is already patched. Filter DLL refreshed. Nothing else to do.");
                return 0;
            }

            var type = module.Types.FirstOrDefault(t => t.FullName == TypeName);
            if (type == null) return Fail("RaceHub changed: type " + TypeName + " not found. Patch not applied.");
            var method = type.Methods.FirstOrDefault(m => m.Name == MethodName && m.Parameters.Count == 0);
            if (method == null || !method.HasBody) return Fail("RaceHub changed: method " + MethodName + " not found. Patch not applied.");

            // Find: ldloc <led>; callvirt HumanInterfaceVisual::get_Index; ldc.i4.1; add; conv.u1; stind.i1
            var ins = method.Body.Instructions;
            var hits = ins.Where(i =>
                (i.OpCode == OpCodes.Callvirt || i.OpCode == OpCodes.Call) &&
                i.Operand is MethodReference mr && mr.Name == "get_Index" &&
                i.Next != null && i.Next.OpCode == OpCodes.Ldc_I4_1 &&
                i.Next.Next != null && i.Next.Next.OpCode == OpCodes.Add &&
                i.Next.Next.Next != null && i.Next.Next.Next.OpCode == OpCodes.Conv_U1).ToList();
            if (hits.Count != 1)
                return Fail("RaceHub changed: expected 1 LED index write in " + MethodName + ", found " + hits.Count + ". Patch not applied.");

            // Reference the filter assembly and its Map(int) method.
            string filterPath = Path.Combine(exeDir, "AsetekLedFilter.dll");
            if (!File.Exists(filterPath)) return Fail("AsetekLedFilter.dll must sit next to the patcher.");
            var filterAsm = AssemblyDefinition.ReadAssembly(filterPath);
            var mapDef = filterAsm.MainModule.Types.First(t => t.FullName == "AsetekLedFilter.LedFilter")
                                  .Methods.First(m => m.Name == "Map");
            var mapRef = module.Import(mapDef);

            var il = method.Body.GetILProcessor();
            il.InsertAfter(hits[0], il.Create(OpCodes.Call, mapRef));
            method.Body.MaxStackSize = Math.Max(method.Body.MaxStackSize, 8);

            // Write to a temp file first; only touch the real DLL once that worked.
            string tmp = target + ".patched.tmp";
            try { asm.Write(tmp); }
            catch { if (File.Exists(tmp)) File.Delete(tmp); throw; }
            if (!File.Exists(backup)) File.Copy(target, backup, false);
            File.Copy(tmp, target, true);
            File.Delete(tmp);
            CopyFilter(exeDir, managedDir);

            Say("Patched RaceHub. Backup: " + backup);
            Say("LEDs listed in %APPDATA%\\Asetek SimSports\\RaceHub\\SkipLeds.txt are no longer sent by RaceHub.");
            return 0;
        }
        catch (AssemblyResolutionException ex)
        {
            return Fail("Could not find RaceHub's own DLL " + ex.AssemblyReference.Name + ". Point the patcher at the Assembly-CSharp.dll inside RaceHub's Managed folder.");
        }
        catch (UnauthorizedAccessException)
        {
            return Fail("Access denied. Close RaceHub and run this as administrator.");
        }
        catch (IOException ex)
        {
            return Fail("File in use or not writable (" + ex.Message + "). Close RaceHub fully (also the tray icon) and try again.");
        }
        catch (Exception ex)
        {
            return Fail(ex.ToString());
        }
    }

    static void CopyFilter(string exeDir, string managedDir)
    {
        File.Copy(Path.Combine(exeDir, "AsetekLedFilter.dll"), Path.Combine(managedDir, "AsetekLedFilter.dll"), true);
    }

    /// <summary>
    /// Closes the RaceHub app (the Unity program in RaceHub's Build folder, plus its crash handler), which locks
    /// Assembly-CSharp.dll while it runs. RaceHub's background service elsewhere in the install keeps running.
    /// </summary>
    static void CloseRaceHub(string target)
    {
        // ...\Build\RaceHub™_Data\Managed\Assembly-CSharp.dll -> ...\Build
        var dataDir = new DirectoryInfo(Path.GetDirectoryName(Path.GetFullPath(target))).Parent;
        if (dataDir == null || dataDir.Parent == null || !dataDir.Name.EndsWith("_Data", StringComparison.OrdinalIgnoreCase)) return;
        string root = dataDir.Parent.FullName.TrimEnd('\\') + "\\";

        var closing = new List<Process>();
        foreach (var p in Process.GetProcesses())
        {
            string path = ImagePath(p.Id);
            if (path != null && path.StartsWith(root, StringComparison.OrdinalIgnoreCase) && p.Id != Process.GetCurrentProcess().Id)
            {
                try { p.Kill(); closing.Add(p); Say("Closed " + Path.GetFileName(path)); }
                catch (Exception ex) { Say("Could not close " + Path.GetFileName(path) + ": " + ex.Message); }
            }
            else p.Dispose();
        }
        foreach (var p in closing) { try { p.WaitForExit(10000); } catch { } p.Dispose(); }
        if (closing.Count > 0) System.Threading.Thread.Sleep(1000);   // let Windows release the files
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    static extern IntPtr OpenProcess(int access, bool inherit, int pid);

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    static extern bool QueryFullProcessImageName(IntPtr process, int flags, StringBuilder name, ref int size);

    [DllImport("kernel32.dll")]
    static extern bool CloseHandle(IntPtr handle);

    static string ImagePath(int pid)
    {
        IntPtr h = OpenProcess(0x1000 /* PROCESS_QUERY_LIMITED_INFORMATION */, false, pid);
        if (h == IntPtr.Zero) return null;
        try
        {
            var sb = new StringBuilder(1024);
            int size = sb.Capacity;
            return QueryFullProcessImageName(h, 0, sb, ref size) ? sb.ToString() : null;
        }
        finally { CloseHandle(h); }
    }

    static void Say(string message)
    {
        Console.WriteLine(message);
        if (_logFile != null) try { File.AppendAllText(_logFile, message + Environment.NewLine); } catch { }
    }

    static int Fail(string message)
    {
        Console.ForegroundColor = ConsoleColor.Red;
        Console.WriteLine(message);
        Console.ResetColor();
        if (_logFile != null) try { File.AppendAllText(_logFile, message + Environment.NewLine); } catch { }
        return 1;
    }
}
