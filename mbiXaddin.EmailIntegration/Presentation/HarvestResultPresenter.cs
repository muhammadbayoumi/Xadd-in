using mbiXaddin.EmailIntegration.Worker;

namespace mbiXaddin.EmailIntegration.Presentation
{
    /// <summary>
    /// Severity of the completion dialog shown after a harvest run.
    /// </summary>
    public enum HarvestPresentationLevel
    {
        Info,
        Warning,
        Error
    }

    /// <summary>
    /// UI-free description of what the harvest completion dialog should say and how it should
    /// be logged. The command maps this to MessageBox icons and logger calls.
    /// </summary>
    public sealed class HarvestPresentation
    {
        public string Message { get; set; }
        public HarvestPresentationLevel Level { get; set; }
    }

    /// <summary>
    /// Maps a worker result to its user-facing presentation. Pure logic, unit-testable
    /// without a message loop.
    /// </summary>
    public static class HarvestResultPresenter
    {
        public static HarvestPresentation Present(WorkerResult result)
        {
            if (result == null)
            {
                return new HarvestPresentation
                {
                    Level = HarvestPresentationLevel.Warning,
                    Message = "Harvest did not return a result."
                };
            }

            switch (result.Status)
            {
                case "Succeeded":
                    return new HarvestPresentation
                    {
                        Level = HarvestPresentationLevel.Info,
                        Message = $"EmailIntegration harvest completed.\nRecords collected: {result.Records}"
                    };
                case "TimedOut":
                    return new HarvestPresentation
                    {
                        Level = HarvestPresentationLevel.Warning,
                        Message = "EmailIntegration harvest timed out."
                    };
                default:
                    return new HarvestPresentation
                    {
                        Level = HarvestPresentationLevel.Error,
                        Message = $"Harvest failed: {result.Error}"
                    };
            }
        }
    }
}
