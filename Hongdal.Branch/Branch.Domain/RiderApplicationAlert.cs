namespace Hongdal.Branch.Domain;

public enum RiderApplicationAlertStatus { Waiting, Checking, Delivered, Failed, Unconfirmed }

public sealed class RiderApplicationAlert
{
    public long RiderApplicationId { get; set; }
    public RiderApplication Application { get; set; } = null!;
    public string RequestNumber { get; set; } = Guid.NewGuid().ToString("N");
    public RiderApplicationAlertStatus Status { get; set; }
    public DateTime? AttemptedAtUtc { get; set; }
    public DateTime? CheckAfterUtc { get; set; }
    public string? ProviderReceipt { get; set; }
}
