using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using JoltPhysicsSharp;
using UnityEngine;

namespace Heretical.Jolt
{
    public static class JoltNative
    {
        public static string ExtraSearchDirectory;

        public static bool IsLoaded { get; private set; }
        public static string LoadedFrom { get; private set; }
        public static string LastFailure { get; private set; }

        static IntPtr handle;
        static bool attempted;

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        delegate void SetProcsFn(IntPtr procs);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        delegate void SetCharListenerFn(IntPtr character, IntPtr listener);

        static readonly Dictionary<string, GCHandle> pinnedProcs = new Dictionary<string, GCHandle>();

        public static void EnsureLoaded()
        {
            if (IsLoaded || attempted) return;
            attempted = true;

            if (!TryLoadNative(out var path, out var failure))
            {
                LastFailure = failure;
                Debug.LogError("[Jolt] Native joltc library not found. " + failure +
                    " Put libjoltc.so / libjoltc.dylib / joltc.dll in Assets/Plugins/JoltNative/<platform>/, " +
                    "or set JoltNative.ExtraSearchDirectory.");
                return;
            }

            LoadedFrom = path;
            IsLoaded = true;
            Debug.Log("[Jolt] Native library loaded from " + path);
        }

        // joltc's *_SetProcs store the raw pointer they are handed; they do NOT copy. The
        // binding passes &<static managed struct> from the CharacterVirtual / PhysicsSystem
        // constructors, pinned only for the duration of that call, so the native globals end
        // up pointing into relocatable GC heap. Under Unity's hosted CoreCLR a compaction
        // moves the block and the next dereference calls through garbage (SIGSEGV inside
        // CharacterVirtual::Update). Re-point each proc global at a pinned box of the same
        // struct so the GC can never move it. Safe to call after every construction.
        public static bool StabilizeProcGlobals()
        {
            if (!IsLoaded || handle == IntPtr.Zero) return false;

            bool dbl = IsDoublePrecision();
            bool ok = true;
            ok &= FixupProcGlobal(typeof(CharacterVirtual), "_procs", "JPH_CharacterContactListener_SetProcs");
            ok &= FixupProcGlobal(typeof(PhysicsSystem),
                dbl ? "_contactListener_ProcsDouble" : "_contactListener_Procs",
                "JPH_ContactListener_SetProcs");
            ok &= FixupProcGlobal(typeof(PhysicsSystem), "_bodyActivationListener_Procs", "JPH_BodyActivationListener_SetProcs");
            return ok;
        }

        // Detach a character's per-instance contact listener so no managed dispatch happens
        // for it at all. Synchronous state (IsSupported/GroundState/GroundNormal/
        // GetNumActiveContacts) is unaffected.
        public static bool NeutralizeCharacterListener(CharacterVirtual ch)
        {
            if (!IsLoaded || handle == IntPtr.Zero || ch == null) return false;
            if (!NativeLibrary.TryGetExport(handle, "JPH_CharacterVirtual_SetListener", out var fn))
            {
                Debug.LogError("[Jolt] Export missing: JPH_CharacterVirtual_SetListener");
                return false;
            }
            Marshal.GetDelegateForFunctionPointer<SetCharListenerFn>(fn).Invoke(ch.Handle, IntPtr.Zero);
            return true;
        }

        static bool FixupProcGlobal(Type owner, string fieldName, string export)
        {
            try
            {
                RuntimeHelpers.RunClassConstructor(owner.TypeHandle);

                var f = owner.GetField(fieldName, BindingFlags.NonPublic | BindingFlags.Static);
                if (f == null)
                {
                    Debug.LogError("[Jolt] Missing static procs field '" + fieldName + "' on " + owner.Name + "; binding layout changed unexpectedly.");
                    return false;
                }

                var box = f.GetValue(null);
                if (box == null) return true;

                // The owner's constructor just re-pointed the native global at the managed
                // static's inline storage, so the previous pinned box is no longer referenced
                // by native code and can be released before pinning the fresh copy.
                if (pinnedProcs.TryGetValue(export, out var old) && old.IsAllocated) old.Free();

                var gh = GCHandle.Alloc(box, GCHandleType.Pinned);
                pinnedProcs[export] = gh;

                if (!NativeLibrary.TryGetExport(handle, export, out var fn))
                {
                    Debug.LogError("[Jolt] Export missing: " + export);
                    return false;
                }

                Marshal.GetDelegateForFunctionPointer<SetProcsFn>(fn).Invoke(gh.AddrOfPinnedObject());
                return true;
            }
            catch (Exception e)
            {
                Debug.LogError("[Jolt] Proc fixup failed for " + owner.Name + "." + fieldName + ": " + e.Message);
                return false;
            }
        }

        static bool IsDoublePrecision()
        {
            var api = typeof(Foundation).Assembly.GetType("JoltPhysicsSharp.JoltApi", throwOnError: false);
            var p = api?.GetProperty("DoublePrecision", BindingFlags.Public | BindingFlags.Static);
            return p != null && (bool)p.GetValue(null);
        }

        static bool TryLoadNative(out string path, out string failure)
        {
            path = null;
            failure = null;

            foreach (var candidate in Candidates(FileName()))
            {
                if (!File.Exists(candidate)) continue;
                if (NativeLibrary.TryLoad(candidate, out handle))
                {
                    path = candidate;
                    return true;
                }
                failure = "Found " + candidate + " but the OS loader rejected it (wrong architecture, wrong precision variant, or missing dependencies).";
            }

            if (failure == null)
                failure = "Searched " + string.Join(" | ", Candidates(FileName()));
            return false;
        }

        static IEnumerable<string> Candidates(string fileName)
        {
            var platformDir = PlatformDirectory();
            var roots = new List<string>();

            if (!string.IsNullOrEmpty(ExtraSearchDirectory)) roots.Add(ExtraSearchDirectory);
            var env = Environment.GetEnvironmentVariable("JOLT_NATIVE_DIR");
            if (!string.IsNullOrEmpty(env)) roots.Add(env);

            roots.Add(Path.Combine(Application.dataPath, "Plugins", "JoltNative"));
            roots.Add(Path.Combine(Application.dataPath, "JoltNative"));
            roots.Add(Path.Combine(AppContext.BaseDirectory, "JoltNative"));
            roots.Add(AppContext.BaseDirectory);

            foreach (var root in roots)
            {
                yield return Path.Combine(root, platformDir, fileName);
                yield return Path.Combine(root, fileName);
            }
        }

        static string FileName()
        {
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows)) return "joltc.dll";
            if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX)) return "libjoltc.dylib";
            return "libjoltc.so";
        }

        static string PlatformDirectory()
        {
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows)) return "windows";
            if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX)) return "macos";
            return RuntimeInformation.OSArchitecture == Architecture.Arm64 ? "linux-arm64" : "linux";
        }
    }
}
