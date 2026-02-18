using System.Windows;
using Microsoft.Extensions.DependencyInjection;
using Application = System.Windows.Application;

namespace PRMon;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();

        var serviceProvider = ((App)Application.Current).Services;
        BlazorWebView.Services = serviceProvider;

        // Focus the underlying WebView2 once navigation completes
        BlazorWebView.BlazorWebViewInitialized += (_, args) =>
        {
            var webview2 = args.WebView;
            webview2.NavigationCompleted += (s, _) =>
            {
                Dispatcher.InvokeAsync(async () =>
                {
                    await System.Threading.Tasks.Task.Delay(150);
                    if (s is Microsoft.Web.WebView2.Wpf.WebView2 wv)
                    {
                        wv.Focus();
                        await wv.ExecuteScriptAsync("document.body.focus()");
                    }
                });
            };
        };
    }
}