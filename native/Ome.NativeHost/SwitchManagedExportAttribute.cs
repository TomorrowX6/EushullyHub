#if EUSHULLY_SWITCH
namespace Ome.NativeHost;

// Mono's interpreter invokes these as ordinary managed methods via the Switch host.
[AttributeUsage(AttributeTargets.Method)]
internal sealed class SwitchManagedExportAttribute : Attribute
{
    public string EntryPoint { get; set; } = "";
}
#endif
