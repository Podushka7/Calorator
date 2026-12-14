namespace Calorator.Interface.UI;

/// <summary>Lets only the latest lookup update the product list.</summary>
internal sealed class ProductLookup(Control owner)
{
    private static readonly TimeSpan TypingDelay = TimeSpan.FromMilliseconds(150);
    private CancellationTokenSource? _current;

    public bool IsRunning => _current is not null;

    public void Cancel()
    {
        var previous = _current;
        _current = null;
        previous?.Cancel();
    }

    public async Task RunAsync(Func<CancellationToken, Task> lookup, bool waitForTyping = false)
    {
        Cancel();
        using var request = new CancellationTokenSource();
        _current = request;

        try
        {
            if (waitForTyping)
                await Task.Delay(TypingDelay, request.Token);

            await lookup(request.Token);
        }
        catch (Exception) when (request.IsCancellationRequested)
        {
            // A newer lookup or a closed view invalidated this request.
        }
        catch (Exception ex)
        {
            UiTheme.Error(owner, ex);
        }
        finally
        {
            if (ReferenceEquals(_current, request))
                _current = null;
        }
    }
}
