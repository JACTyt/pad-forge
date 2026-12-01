using System.Runtime.InteropServices;
using System.Text;

namespace PadForge.Engine.Input;

/// <summary>
/// Recognises virtual controllers created by emulation drivers (ours or anyone's) so they are never listed as
/// physical inputs: walks the PnP device tree upwards and checks each ancestor's service / hardware ids for
/// ViGEmBus or usbip (VIIPER).
/// </summary>
public static unsafe partial class VirtualDeviceFilter
{
    private static readonly string[] Markers = ["vigem", "usbip"];
    private const int MaxDepth = 8;

    public static bool IsVirtual(string? instanceId)
    {
        if (string.IsNullOrEmpty(instanceId)) return false;
        try
        {
            if (CM_Locate_DevNodeW(out var node, instanceId, 0) != 0) return false;
            for (var depth = 0; depth < MaxDepth; depth++)
            {
                if (HasMarker(node)) return true;
                if (CM_Get_Parent(out var parent, node, 0) != 0) return false;
                node = parent;
            }
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException)
        {
            return false;
        }
        return false;
    }

    /// <summary>Ids/services along the ancestor chain (diagnostics).</summary>
    public static IReadOnlyList<string> Describe(string instanceId)
    {
        var result = new List<string>();
        if (CM_Locate_DevNodeW(out var node, instanceId, 0) != 0) return result;
        for (var depth = 0; depth < MaxDepth; depth++)
        {
            result.Add($"{DeviceId(node)} | svc={Property(node, CmDrpService)} | hw={Property(node, CmDrpHardwareId)}");
            if (CM_Get_Parent(out var parent, node, 0) != 0) break;
            node = parent;
        }
        return result;
    }

    private static bool HasMarker(uint node)
    {
        var text = DeviceId(node) + "|" + Property(node, CmDrpService) + "|" + Property(node, CmDrpHardwareId);
        return Markers.Any(m => text.Contains(m, StringComparison.OrdinalIgnoreCase));
    }

    private static string DeviceId(uint node)
    {
        var buffer = stackalloc char[512];
        return CM_Get_Device_IDW(node, buffer, 512, 0) == 0 ? new string(buffer) : "";
    }

    private static string Property(uint node, uint property)
    {
        const int size = 1024;
        var buffer = stackalloc byte[size];
        var length = (uint)size;
        if (CM_Get_DevNode_Registry_PropertyW(node, property, out _, buffer, ref length, 0) != 0) return "";
        // REG_SZ or REG_MULTI_SZ (UTF-16): join entries.
        return Encoding.Unicode.GetString(buffer, (int)Math.Min(length, (uint)size)).Replace('\0', ';').Trim(';');
    }

    private const uint CmDrpHardwareId = 0x00000002;
    private const uint CmDrpService = 0x00000005;

    [LibraryImport("cfgmgr32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial uint CM_Locate_DevNodeW(out uint devInst, string deviceId, uint flags);

    [LibraryImport("cfgmgr32.dll")]
    private static partial uint CM_Get_Parent(out uint parent, uint devInst, uint flags);

    [LibraryImport("cfgmgr32.dll")]
    private static partial uint CM_Get_Device_IDW(uint devInst, char* buffer, uint length, uint flags);

    [LibraryImport("cfgmgr32.dll")]
    private static partial uint CM_Get_DevNode_Registry_PropertyW(uint devInst, uint property, out uint regType,
        byte* buffer, ref uint length, uint flags);
}
