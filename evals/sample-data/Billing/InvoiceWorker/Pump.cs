namespace Shop.Billing.InvoiceWorker;

/// <summary>Drives a unit of work on a loop with a short pause when there is nothing to do. The host passes the work in.</summary>
public class WorkLoop(InvoicingOptions options)
{
    public int Iterations { get; private set; }

    public async Task Run(Func<Task<bool>> step, CancellationToken stop)
    {
        while (!stop.IsCancellationRequested)
        {
            bool progressed;
            try
            {
                progressed = await step();
            }
            catch (Exception)
            {
                progressed = false;
            }

            Iterations++;
            if (!progressed) await Task.Delay(TimeSpan.FromMilliseconds(options.PollWaitMs), stop);
        }
    }
}
