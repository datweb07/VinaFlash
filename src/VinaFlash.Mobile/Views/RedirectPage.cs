namespace VinaFlash.Mobile.Views;

/// <summary>Trang trung gian cho route của bản cũ: mở lên là chuyển ngay sang tab mới.</summary>
public sealed class RedirectPage : ContentPage
{
    private readonly string _target;

    public RedirectPage(string target) => _target = target;

    protected override void OnNavigatedTo(NavigatedToEventArgs args)
    {
        base.OnNavigatedTo(args);
        Dispatcher.Dispatch(() => _ = Shell.Current.GoToAsync(_target));
    }
}

public sealed class RedirectRouteFactory(string target) : RouteFactory
{
    public override Element GetOrCreate() => new RedirectPage(target);

    public override Element GetOrCreate(IServiceProvider services) => new RedirectPage(target);
}
