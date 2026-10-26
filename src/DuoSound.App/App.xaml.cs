using System.Windows;
namespace DuoSound.Desktop;
public partial class App : Application
{
    private Mutex? instance;
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        // Used by CI after installation: exercises WPF startup/resources without requiring audio hardware.
        if(e.Args.Contains("--smoke-test"))
        {
            try {
                var window=new MainWindow(true); window.Show();
                Dispatcher.InvokeAsync(async ()=> { await Task.Delay(1200); window.Close(); Shutdown(0); });
            } catch {Shutdown(2);} return;
        }
        instance=new Mutex(true,"Local\\DuoSound.Desktop.0",out bool created);
        if(!created) { MessageBox.Show("DuoSound est déjà ouvert dans la zone de notification.","DuoSound");Shutdown();return; }
        try {new MainWindow().Show();}
        catch {MessageBox.Show("Impossible d’ouvrir DuoSound. Vérifiez les sorties audio dans Windows.","DuoSound");Shutdown(1);}
    }
    protected override void OnExit(ExitEventArgs e) { instance?.Dispose();base.OnExit(e); }
}
