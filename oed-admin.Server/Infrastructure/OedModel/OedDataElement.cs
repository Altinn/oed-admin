using Altinn.Platform.Storage.Interface.Models;

namespace oed_admin.Server.Infrastructure.OedModel;

/// <summary>
/// The Storage data element that once held an estate's OED_M: data type <c>oed</c>. Where one is left, it is a frozen
/// copy from before the migration (Altinn/oed#1907) and never read. The same rule as the oed app's
/// <c>OedDataElement</c>.
/// </summary>
public static class OedDataElement
{
    public const string DataType = "oed";

    /// <summary>Whether the element is of the <c>oed</c> data type, whatever its content type. For guards.</summary>
    public static bool IsOedElement(DataElement element) =>
        string.Equals(element.DataType, DataType, StringComparison.Ordinal);
}
