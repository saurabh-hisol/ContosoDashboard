namespace ContosoDashboard.Models;

public enum DocumentAvailabilityStatus
{
    PendingScan,
    Available,
    Rejected,
    Failed
}

public enum DocumentScanOperation
{
    Upload,
    Replace
}

public enum DocumentScanJobStatus
{
    Pending,
    Processing,
    Clean,
    Rejected,
    Failed
}

public enum DocumentActivityAction
{
    Upload,
    Download,
    Preview,
    Delete,
    Share,
    RevokeShare,
    MetadataChange,
    Replace
}
