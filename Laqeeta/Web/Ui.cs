namespace Laqeeta.Api.Web;

public static class Ui
{
    /// <summary>Refined status badge classes for any status enum.</summary>
    public static string BadgeClass(Enum status) => status.ToString() switch
    {
        "Open" or "InStorage" => "lq-badge lq-badge-primary",
        "Matched" or "Pending" => "lq-badge lq-badge-warning",
        "Suggested" or "Verified" => "lq-badge lq-badge-info",
        "Confirmed" or "Returned" or "HandedOver" => "lq-badge lq-badge-success",
        "Rejected" or "Disposed" => "lq-badge lq-badge-danger",
        _ => "lq-badge lq-badge-neutral"
    };
}