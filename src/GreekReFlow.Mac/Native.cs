using System.Runtime.InteropServices;

// GreekReFlow for macOS
// Copyright (C) 2026 Efstathios Tsasakos and contributors
// Licensed under the GNU General Public License v3.0 (GPLv3)

namespace GreekFlow.Mac
{
    /// <summary>The macOS functions GreekReFlow calls: Core Foundation, Core Graphics event taps, Text Input Sources, the Objective-C runtime.</summary>
    internal static unsafe class Native
    {
        public const string CoreFoundation = "/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation";
        public const string CoreGraphics = "/System/Library/Frameworks/CoreGraphics.framework/CoreGraphics";
        public const string Carbon = "/System/Library/Frameworks/Carbon.framework/Carbon";
        public const string ApplicationServices = "/System/Library/Frameworks/ApplicationServices.framework/ApplicationServices";
        public const string ObjC = "/usr/lib/libobjc.A.dylib";
        public const string AppKit = "/System/Library/Frameworks/AppKit.framework/AppKit";

        // ---- Core Foundation ----

        [StructLayout(LayoutKind.Sequential)]
        public struct CFRange
        {
            public nint Location, Length;
            public CFRange(nint location, nint length) { Location = location; Length = length; }
        }

        [DllImport(CoreFoundation)] public static extern void CFRelease(IntPtr cf);
        [DllImport(CoreFoundation)] public static extern IntPtr CFRetain(IntPtr cf);
        [DllImport(CoreFoundation)] public static extern nint CFArrayGetCount(IntPtr array);
        [DllImport(CoreFoundation)] public static extern IntPtr CFArrayGetValueAtIndex(IntPtr array, nint index);
        [DllImport(CoreFoundation)] public static extern nint CFStringGetLength(IntPtr str);
        [DllImport(CoreFoundation)] public static extern void CFStringGetCharacters(IntPtr str, CFRange range, char* buffer);
        [DllImport(CoreFoundation)] public static extern IntPtr CFStringCreateWithCharacters(IntPtr allocator, char* chars, nint length);
        [DllImport(CoreFoundation)] public static extern nuint CFGetTypeID(IntPtr cf);
        [DllImport(CoreFoundation)] public static extern nuint CFStringGetTypeID();
        [DllImport(CoreFoundation)] public static extern nuint CFBooleanGetTypeID();
        [DllImport(CoreFoundation)] public static extern byte CFBooleanGetValue(IntPtr boolean);
        [DllImport(CoreFoundation)] public static extern byte* CFDataGetBytePtr(IntPtr data);
        [DllImport(CoreFoundation)]
        public static extern IntPtr CFDictionaryCreate(IntPtr allocator, IntPtr* keys, IntPtr* values, nint count, IntPtr keyCallBacks, IntPtr valueCallBacks);
        [DllImport(CoreFoundation)] public static extern IntPtr CFMachPortCreateRunLoopSource(IntPtr allocator, IntPtr port, nint order);
        [DllImport(CoreFoundation)] public static extern IntPtr CFRunLoopGetMain();
        [DllImport(CoreFoundation)] public static extern void CFRunLoopAddSource(IntPtr runLoop, IntPtr source, IntPtr mode);
        [DllImport(CoreFoundation)] public static extern void CFRunLoopAddTimer(IntPtr runLoop, IntPtr timer, IntPtr mode);
        [DllImport(CoreFoundation)] public static extern double CFAbsoluteTimeGetCurrent();
        [DllImport(CoreFoundation)]
        public static extern IntPtr CFRunLoopTimerCreate(IntPtr allocator, double fireDate, double interval, nuint flags, nint order,
            delegate* unmanaged<IntPtr, IntPtr, void> callout, IntPtr context);
        [DllImport(CoreFoundation)] public static extern void CFRunLoopTimerInvalidate(IntPtr timer);

        public static string? ToStringOrNull(IntPtr cfString)
        {
            if (cfString == IntPtr.Zero || CFGetTypeID(cfString) != CFStringGetTypeID()) return null;
            nint length = CFStringGetLength(cfString);
            if (length == 0) return "";
            char[] buffer = new char[length];
            fixed (char* p = buffer) CFStringGetCharacters(cfString, new CFRange(0, length), p);
            return new string(buffer);
        }

        /// <summary>A new CFString; the caller releases it.</summary>
        public static IntPtr CFString(string text)
        {
            fixed (char* p = text) return CFStringCreateWithCharacters(IntPtr.Zero, p, text.Length);
        }

        /// <summary>The value of an exported global such as kCFRunLoopCommonModes (a pointer to an object).</summary>
        public static IntPtr Global(string library, string name) => Marshal.ReadIntPtr(NativeLibrary.GetExport(NativeLibrary.Load(library), name));

        /// <summary>The address of an exported global, for structs such as kCFTypeDictionaryKeyCallBacks.</summary>
        public static IntPtr GlobalAddress(string library, string name) => NativeLibrary.GetExport(NativeLibrary.Load(library), name);

        // ---- Core Graphics events ----

        public const int kCGSessionEventTap = 1;
        public const int kCGHeadInsertEventTap = 0;
        public const int kCGEventTapOptionDefault = 0;
        public const int kCGHIDEventTap = 0;

        public const uint kCGEventLeftMouseDown = 1;
        public const uint kCGEventRightMouseDown = 3;
        public const uint kCGEventKeyDown = 10;
        public const uint kCGEventKeyUp = 11;
        public const uint kCGEventFlagsChanged = 12;
        public const uint kCGEventOtherMouseDown = 25;
        public const uint kCGEventTapDisabledByTimeout = 0xFFFFFFFE;
        public const uint kCGEventTapDisabledByUserInput = 0xFFFFFFFF;

        public const int kCGKeyboardEventAutorepeat = 8;
        public const int kCGKeyboardEventKeycode = 9;
        public const int kCGEventTargetUnixProcessID = 40;
        public const int kCGEventSourceUserData = 42;

        public const ulong kCGEventFlagMaskAlphaShift = 0x00010000;
        public const ulong kCGEventFlagMaskShift = 0x00020000;
        public const ulong kCGEventFlagMaskControl = 0x00040000;
        public const ulong kCGEventFlagMaskAlternate = 0x00080000;
        public const ulong kCGEventFlagMaskCommand = 0x00100000;

        public const int kCGEventSourceStatePrivate = -1;

        [DllImport(CoreGraphics)]
        public static extern IntPtr CGEventTapCreate(int tap, int place, int options, ulong eventsOfInterest,
            delegate* unmanaged<IntPtr, uint, IntPtr, IntPtr, IntPtr> callback, IntPtr userInfo);
        [DllImport(CoreGraphics)] public static extern void CGEventTapEnable(IntPtr tap, byte enable);
        [DllImport(CoreGraphics)] public static extern long CGEventGetIntegerValueField(IntPtr evt, int field);
        [DllImport(CoreGraphics)] public static extern void CGEventSetIntegerValueField(IntPtr evt, int field, long value);
        [DllImport(CoreGraphics)] public static extern ulong CGEventGetFlags(IntPtr evt);
        [DllImport(CoreGraphics)] public static extern void CGEventSetFlags(IntPtr evt, ulong flags);
        [DllImport(CoreGraphics)] public static extern ulong CGEventGetTimestamp(IntPtr evt);
        [DllImport(CoreGraphics)] public static extern IntPtr CGEventCreateCopy(IntPtr evt);
        [DllImport(CoreGraphics)] public static extern IntPtr CGEventSourceCreate(int stateId);
        [DllImport(CoreGraphics)] public static extern IntPtr CGEventCreateKeyboardEvent(IntPtr source, ushort virtualKey, byte keyDown);
        [DllImport(CoreGraphics)] public static extern void CGEventKeyboardSetUnicodeString(IntPtr evt, nuint length, char* text);
        [DllImport(CoreGraphics)] public static extern void CGEventPost(int tap, IntPtr evt);
        [DllImport(CoreGraphics)] public static extern byte CGPreflightListenEventAccess();
        [DllImport(CoreGraphics)] public static extern byte CGRequestListenEventAccess();
        [DllImport(CoreGraphics)] public static extern byte CGPreflightPostEventAccess();
        [DllImport(CoreGraphics)] public static extern byte CGRequestPostEventAccess();

        // ---- Accessibility ----

        [DllImport(ApplicationServices)] public static extern byte AXIsProcessTrustedWithOptions(IntPtr options);

        // ---- Text Input Sources (keyboard layouts) ----

        [DllImport(Carbon)] public static extern IntPtr TISCopyCurrentKeyboardInputSource();
        [DllImport(Carbon)] public static extern IntPtr TISCreateInputSourceList(IntPtr properties, byte includeAllInstalled);
        [DllImport(Carbon)] public static extern IntPtr TISGetInputSourceProperty(IntPtr source, IntPtr propertyKey);
        [DllImport(Carbon)] public static extern int TISSelectInputSource(IntPtr source);
        [DllImport(Carbon)] public static extern byte LMGetKbdType();
        [DllImport(Carbon)]
        public static extern int UCKeyTranslate(byte* keyLayout, ushort virtualKeyCode, ushort keyAction, uint modifierKeyState,
            uint keyboardType, uint keyTranslateOptions, uint* deadKeyState, nuint maxStringLength, nuint* actualStringLength, char* unicodeString);

        // ---- Objective-C runtime ----

        [DllImport(ObjC)] public static extern IntPtr objc_getClass(string name);
        [DllImport(ObjC)] public static extern IntPtr sel_registerName(string name);
        [DllImport(ObjC)] public static extern IntPtr objc_allocateClassPair(IntPtr superclass, string name, nint extraBytes);
        [DllImport(ObjC)] public static extern void objc_registerClassPair(IntPtr cls);
        [DllImport(ObjC)] public static extern byte class_addMethod(IntPtr cls, IntPtr name, IntPtr imp, string types);

        [DllImport(ObjC, EntryPoint = "objc_msgSend")] public static extern IntPtr Send(IntPtr receiver, IntPtr selector);
        [DllImport(ObjC, EntryPoint = "objc_msgSend")] public static extern IntPtr Send(IntPtr receiver, IntPtr selector, IntPtr a);
        [DllImport(ObjC, EntryPoint = "objc_msgSend")] public static extern IntPtr Send(IntPtr receiver, IntPtr selector, IntPtr a, IntPtr b);
        [DllImport(ObjC, EntryPoint = "objc_msgSend")] public static extern IntPtr Send(IntPtr receiver, IntPtr selector, IntPtr a, IntPtr b, IntPtr c);
        [DllImport(ObjC, EntryPoint = "objc_msgSend")] public static extern IntPtr Send(IntPtr receiver, IntPtr selector, double a);
        [DllImport(ObjC, EntryPoint = "objc_msgSend")] public static extern IntPtr SendBool(IntPtr receiver, IntPtr selector, byte a);
        [DllImport(ObjC, EntryPoint = "objc_msgSend")] public static extern nint SendNint(IntPtr receiver, IntPtr selector);
        [DllImport(ObjC, EntryPoint = "objc_msgSend")] public static extern int SendInt(IntPtr receiver, IntPtr selector, int a);

        private static readonly Dictionary<string, IntPtr> Selectors = new Dictionary<string, IntPtr>();

        public static IntPtr Sel(string name)
        {
            if (!Selectors.TryGetValue(name, out IntPtr sel)) Selectors[name] = sel = sel_registerName(name);
            return sel;
        }

        public static IntPtr Class(string name) => objc_getClass(name);

        /// <summary>Opens a URL, a file or a System Settings page, as Finder would.</summary>
        public static void Open(params string[] arguments)
        {
            try { System.Diagnostics.Process.Start("/usr/bin/open", arguments)?.Dispose(); }
            catch { /* nothing to open it with */ }
        }

        /// <summary>Brings GreekReFlow to the front, so a window it shows gets the keyboard (it has no Dock icon).</summary>
        public static void ActivateApp()
        {
            IntPtr app = Send(Class("NSApplication"), Sel("sharedApplication"));
            SendBool(app, Sel("activateIgnoringOtherApps:"), 1);
        }

        /// <summary>An autoreleased NSString.</summary>
        public static IntPtr NSString(string text)
        {
            IntPtr cf = CFString(text);
            // CFString and NSString are the same object: hand it to the autorelease pool.
            return Send(cf, Sel("autorelease"));
        }
    }
}
