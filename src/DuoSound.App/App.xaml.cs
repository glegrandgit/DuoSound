using System.Windows;
namespace DuoSound.Desktop;
public partial class App : Application
{
    private Mutex? instance;
    private EventWaitHandle? shutdownSignal;
    private RegisteredWaitHandle? shutdownWait;
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        if(e.Args.Contains("--shutdown")) {
            try {using var signal=EventWaitHandle.OpenExisting("Local\\DuoSound.Shutdown.0");signal.Set();}
            catch(WaitHandleCannotBeOpenedException) { }
            Shutdown(0); return;
        }
        // Used by CI after installation: exercises WPF startup/resources without requiring audio hardware.
        if(e.Args.Contains("--smoke-test"))
        {
            try {
                var window=new MainWindow(true); window.Show();
                Dispatcher.InvokeAsync(async ()=> {
                    try {
                        await Task.Delay(1200);
                        if(e.Args.Length>1) window.CaptureValidationImages(e.Args[1]);
                        window.Close();Shutdown(0);
                    } catch {Shutdown(3);}
                });
            } catch {Shutdown(2);} return;
        }
        instance=new Mutex(true,"Local\\DuoSound.Desktop.0",out bool created);
        if(!created) { MessageBox.Show("DuoSound est déjà ouvert dans la zone de notification.","DuoSound");Shutdown();return; }
        try {
            var window=new MainWindow();
            shutdownSignal=new EventWaitHandle(false,EventResetMode.AutoReset,"Local\\DuoSound.Shutdown.0");
            shutdownWait=ThreadPool.RegisterWaitForSingleObject(shutdownSignal,(_,_)=>Dispatcher.BeginInvoke(window.RequestExit),null,Timeout.Infinite,false);
            window.Show();
        }
        catch {MessageBox.Show("Impossible d’ouvrir DuoSound. Vérifiez les sorties audio dans Windows.","DuoSound");Shutdown(1);}
    }
    protected override void OnExit(ExitEventArgs e) { shutdownWait?.Unregister(null);shutdownSignal?.Dispose();instance?.Dispose();base.OnExit(e); }
}
