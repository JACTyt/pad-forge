using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using PadForge.Engine.Input;

namespace PadForge.Engine.Hiding;

/// <summary>
/// PnP device tree helpers for hiding: which device nodes make up one physical controller, and which XUSB
/// (XInput) device sits behind an XInput slot.
/// </summary>
public static unsafe partial class PnpTree
{
    /// <summary>GUID_DEVINTERFACE_XUSB: every XInput-compatible device (wired, wireless receiver slots, virtual).</summary>
    private static readonly Guid XusbInterface = new("EC87F1E3-C13B-4100-B5F7-8B84D54260CB");

    /// <summary>Services of controller nodes HidHide can filter besides HID: Xbox 360 (XUSB) and Xbox One (GIP).</summary>
    private static readonly string[] PadServices = ["xusb22", "xboxgip", "dc1-controller"];

    private const int MaxDepth = 6;

    [GeneratedRegex(@"VID_([0-9A-F]{4})&PID_([0-9A-F]{4})", RegexOptions.IgnoreCase)]
    private static partial Regex VidPidRegex();

    /// <summary>"046D:C21F" from an instance id such as <c>USB\VID_046D&amp;PID_C21F&amp;IG_07\...</c>; null if none.</summary>
    public static string? VidPidKey(string instanceId)
    {
        var m = VidPidRegex().Match(instanceId);
        return m.Success ? $"{m.Groups[1].Value}:{m.Groups[2].Value}".ToUpperInvariant() : null;
    }

    /// <summary>
    /// Physical XUSB device of an XInput pad with this VID:PID, or null when there is none or several identical
    /// physical pads (the slot → device link is not exposed by XInput, so it cannot be told apart).
    /// </summary>
    public static string? XusbInstanceFor(ushort vid, ushort pid)
    {
        var key = $"{vid:X4}:{pid:X4}";
        var matches = InterfaceInstanceIds(XusbInterface)
            .Where(id => VidPidKey(id) == key && !VirtualDeviceFilter.IsVirtual(id))
            .ToList();
        return matches.Count == 1 ? matches[0] : null;
    }

    /// <summary>
    /// Every node to hide so games see none of this controller: climbs to the topmost ancestor with the same
    /// VID:PID (the USB device), then takes its XInput node (if any) and all HID nodes below it. A pad in
    /// XInput mode is thus hidden from both XInput and DirectInput, whichever of its nodes was opened.
    /// </summary>
    public static IReadOnlyList<string> HideSet(string instanceId)
    {
        var result = new List<string> { instanceId };
        try
        {
            var key = VidPidKey(instanceId);
            if (key is null || CM_Locate_DevNodeW(out var node, instanceId, 0) != 0) return result;

            var root = node;
            for (var depth = 0; depth < MaxDepth; depth++)
            {
                if (CM_Get_Parent(out var parent, root, 0) != 0 || VidPidKey(DeviceId(parent)) != key) break;
                root = parent;
            }

            foreach (var n in Subtree(root, 0))
            {
                var id = DeviceId(n);
                if (id.Length == 0 || result.Contains(id, StringComparer.OrdinalIgnoreCase)) continue;
                if (id.StartsWith(@"HID\", StringComparison.OrdinalIgnoreCase)
                    || PadServices.Contains(Service(n), StringComparer.OrdinalIgnoreCase))
                {
                    result.Add(id);
                }
            }
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException)
        {
        }
        return result;
    }

    private static IEnumerable<uint> Subtree(uint node, int depth)
    {
        yield return node;
        if (depth >= MaxDepth || CM_Get_Child(out var child, node, 0) != 0) yield break;
        while (true)
        {
            foreach (var n in Subtree(child, depth + 1)) yield return n;
            if (CM_Get_Sibling(out var next, child, 0) != 0) yield break;
            child = next;
        }
    }

    private static IReadOnlyList<string> InterfaceInstanceIds(Guid iface)
    {
        try
        {
            if (CM_Get_Device_Interface_List_SizeW(out var length, ref iface, null, CmGetDeviceInterfaceListPresent) != 0
                || length <= 1)
            {
                return [];
            }
            var buffer = new char[length];
            fixed (char* p = buffer)
            {
                if (CM_Get_Device_Interface_ListW(ref iface, null, p, length, CmGetDeviceInterfaceListPresent) != 0) return [];
            }
            return new string(buffer).Split('\0', StringSplitOptions.RemoveEmptyEntries)
                .Select(DeviceInstanceId.FromInterfacePath)
                .OfType<string>()
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException)
        {
            return [];
        }
    }

    private static string DeviceId(uint node)
    {
        var buffer = stackalloc char[512];
        return CM_Get_Device_IDW(node, buffer, 512, 0) == 0 ? new string(buffer) : "";
    }

    private static string Service(uint node)
    {
        const int size = 512;
        var buffer = stackalloc byte[size];
        var length = (uint)size;
        if (CM_Get_DevNode_Registry_PropertyW(node, CmDrpService, out _, buffer, ref length, 0) != 0) return "";
        return Encoding.Unicode.GetString(buffer, (int)Math.Min(length, (uint)size)).TrimEnd('\0');
    }

    private const uint CmDrpService = 0x00000005;
    private const uint CmGetDeviceInterfaceListPresent = 0;

    [LibraryImport("cfgmgr32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial uint CM_Locate_DevNodeW(out uint devInst, string deviceId, uint flags);

    [LibraryImport("cfgmgr32.dll")]
    private static partial uint CM_Get_Parent(out uint parent, uint devInst, uint flags);

    [LibraryImport("cfgmgr32.dll")]
    private static partial uint CM_Get_Child(out uint child, uint devInst, uint flags);

    [LibraryImport("cfgmgr32.dll")]
    private static partial uint CM_Get_Sibling(out uint sibling, uint devInst, uint flags);

    [LibraryImport("cfgmgr32.dll")]
    private static partial uint CM_Get_Device_IDW(uint devInst, char* buffer, uint length, uint flags);

    [LibraryImport("cfgmgr32.dll")]
    private static partial uint CM_Get_DevNode_Registry_PropertyW(uint devInst, uint property, out uint regType,
        byte* buffer, ref uint length, uint flags);

    [LibraryImport("cfgmgr32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial uint CM_Get_Device_Interface_List_SizeW(out uint length, ref Guid interfaceClass,
        string? deviceId, uint flags);

    [LibraryImport("cfgmgr32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial uint CM_Get_Device_Interface_ListW(ref Guid interfaceClass, string? deviceId, char* buffer,
        uint length, uint flags);
}
