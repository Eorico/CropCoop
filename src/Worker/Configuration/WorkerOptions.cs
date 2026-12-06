namespace Worker.Configuration;

public sealed class WorkerOptions
{
    public const string SectionName = "Worker";

    // How often the worker logs that it is alive. Real jobs (sync, progression,
    // reporting) arrive in later phases and get their own schedules.
    public int HeartbeatSeconds { get; set; } = 300;
}
