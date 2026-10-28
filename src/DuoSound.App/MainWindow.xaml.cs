using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using DuoSound.Core;
using Microsoft.Win32;
using Forms = System.Windows.Forms;

namespace DuoSound.Desktop;
public partial class MainWindow : Window
{
    private readonly PreferenceStore store = new(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"DuoSound","settings.json"));
    private Preferences preferences = new();
    private DeviceCatalog? catalog;
    private readonly AudioSession session = new();
    private readonly SemaphoreSlim lifecycle = new(1,1);
    private readonly DispatcherTimer refreshTimer = new() { Interval=TimeSpan.FromMilliseconds(350) };
    private Forms.NotifyIcon? tray;
    private bool loaded, refreshing, exiting, changingTheme, busy;
    private readonly bool smoke;
    private bool stopOnRefresh;
    public MainWindow(bool smokeTest=false)
    {
        smoke=smokeTest;
        InitializeComponent();
        if(smoke) { Welcome.Visibility=Visibility.Collapsed;Share.IsEnabled=false;Status.Text="Vérification de démarrage · aucun audio";return; }
        preferences=store.Load();
        FirstVolume.Value=Math.Min(.5,preferences.FirstVolume*1)*100;
        SecondVolume.Value=Math.Min(.5,preferences.SecondVolume*1)*100;
        Delay.Value=preferences.DelayMs;
        Welcome.Visibility=preferences.Onboarded?Visibility.Collapsed:Visibility.Visible;
        DarkTheme.IsChecked=preferences.Dark; Startup.IsChecked=preferences.Startup;
        ApplyTheme(preferences.Dark);
        catalog=new DeviceCatalog(); catalog.Changed+=DevicesChanged;
        session.Faulted+=SessionFaulted;
        refreshTimer.Tick+=async (_,_)=> {
            refreshTimer.Stop();
            bool affected=stopOnRefresh;
            if(stopOnRefresh) {stopOnRefresh=false;await StopAsync("La connexion audio a changé. Vérifiez vos casques et relancez le partage.");}
            RefreshDevices(affected);
        };
        CreateTray();SystemEvents.PowerModeChanged+=PowerChanged;
        loaded=true; RefreshDevices();LevelsChanged(this,new RoutedPropertyChangedEventArgs<double>(0,0));
    }
    private Endpoint? Selected(ComboBox box)=>box.SelectedItem as Endpoint;
    private void RefreshDevices(bool preserveStatus=false)
    {
        if(catalog is null || exiting) return;
        refreshing=true;
        try
        {
            var first=Selected(First)?.Choice??preferences.First;
            var second=Selected(Second)?.Choice??preferences.Second;
            var source=Selected(Source)?.Choice??preferences.Source;
            var list=catalog.List(); var active=list.Where(x=>x.Active).Select(x=>x.Choice).ToArray();
            First.ItemsSource=list;Second.ItemsSource=list;Source.ItemsSource=list;
            First.SelectedItem=list.FirstOrDefault(x=>x.Id==RouteRules.Resolve(first,active)?.Id);
            Second.SelectedItem=list.FirstOrDefault(x=>x.Id==RouteRules.Resolve(second,active)?.Id);
            Source.SelectedItem=list.FirstOrDefault(x=>x.Id==(RouteRules.Resolve(source,active)?.Id??catalog.DefaultId()));
            if(source?.Id!=Selected(Source)?.Id) SilentSource.IsChecked=false;
            if(!session.Running) FirstState.Text=SecondState.Text="Disponibilité Windows seulement · vérifiée au démarrage.";
            if(!session.Running && !preserveStatus) Status.Text="Choisissez deux casques et confirmez la source du son.";
        }
        catch(Exception e) {Report("Impossible d’actualiser les sorties audio. Vérifiez Windows.",e);}
        finally {refreshing=false;UpdateControls();}
    }
    private void DevicesChanged(string id,bool important)
    {
        if(exiting) return;
        Dispatcher.BeginInvoke(()=> {
            if(exiting)return;
            if(important && session.Lifecycle.AffectedBy(id)) stopOnRefresh=true;
            refreshTimer.Stop();refreshTimer.Start();
        });
    }
    private void SessionFaulted(Exception e)
    {
        if(exiting)return;
        Dispatcher.BeginInvoke(async ()=> {if(exiting)return;await StopAsync("Le partage a été interrompu. Vérifiez la connexion Bluetooth dans Windows.");Report(Status.Text,e);});
    }
    private void PowerChanged(object sender,PowerModeChangedEventArgs e)
    {
        if(exiting || e.Mode==PowerModes.StatusChange)return;
        Dispatcher.BeginInvoke(async ()=> {
            await StopAsync(e.Mode==PowerModes.Suspend?"Partage arrêté avant la mise en veille.":"Le PC est réveillé. Relancez le partage quand vos casques sont connectés.");
            if(e.Mode==PowerModes.Resume)RefreshDevices();
        });
    }
    private async void ShareClick(object sender,RoutedEventArgs e)
    {
        if(busy || exiting)return;
        if(session.Running) {await StopAsync("Le partage est arrêté.");return;}
        var source=Selected(Source);var first=Selected(First);var second=Selected(Second);
        if(source is null || first is null || second is null)return;
        bool silent=SilentSource.IsChecked==true;
        await lifecycle.WaitAsync();
        try
        {
            if(exiting)return;
            SetBusy(true);Status.Text="Préparation de vos casques…";
            session.SetLevels(FirstVolume.Value/100,SecondVolume.Value/100,(int)Delay.Value);
            await Task.Run(()=>session.Start(source.Id,first.Id,second.Id,silent));
            FirstState.Text=SecondState.Text="Sortie ouverte · lecture demandée par Windows";
            Status.Text="Le son est partagé. La synchronisation acoustique reste à ajuster si nécessaire.";
            Save();
        }
        catch(Exception error) {Report("Impossible de démarrer le partage. Vérifiez les sorties audio dans Windows.",error);}
        finally {SetBusy(false);lifecycle.Release();}
    }
    private async Task StopAsync(string message)
    {
        await lifecycle.WaitAsync();
        try {SetBusy(true);await Task.Run(session.Stop);Status.Text=message;
            FirstState.Text=SecondState.Text="À vérifier au prochain démarrage.";}
        catch(Exception error) {Report("Le partage est arrêté. Une ressource audio a signalé une erreur.",error);}
        finally {SetBusy(false);lifecycle.Release();}
    }
    private void SetBusy(bool busy)
    {
        this.busy=busy;
        if(tray?.ContextMenuStrip is { } menu) menu.Items[1].Enabled=!busy;
        Share.IsEnabled=!busy;Refresh.IsEnabled=!busy;
        First.IsEnabled=Second.IsEnabled=Source.IsEnabled=SilentSource.IsEnabled=!busy&&!session.Running;
        if(!busy)UpdateControls();
    }
    private void UpdateControls()
    {
        if(!loaded)return;
        Share.Content=session.Running?"Arrêter le partage":"Écouter ensemble";
        Share.IsEnabled=session.Running || (Selected(First)?.Active==true && Selected(Second)?.Active==true && Selected(Source)?.Active==true &&
            Selected(First)?.Id!=Selected(Second)?.Id && Selected(Source)?.Id!=Selected(First)?.Id && Selected(Source)?.Id!=Selected(Second)?.Id && SilentSource.IsChecked==true);
        First.IsEnabled=Second.IsEnabled=Source.IsEnabled=SilentSource.IsEnabled=Delay.IsEnabled=!session.Running;
        if(tray?.ContextMenuStrip is { } menu) {menu.Items[1].Text=session.Running?"Arrêter le partage":"Écouter ensemble";menu.Items[1].Enabled=Share.IsEnabled;}
    }
    private void SelectionChanged(object sender,SelectionChangedEventArgs e) {if(!loaded||refreshing)return;if(ReferenceEquals(sender,Source))SilentSource.IsChecked=false;Save();UpdateControls();}
    private void RouteChecked(object sender,RoutedEventArgs e) {if(loaded)UpdateControls();}
    private void LevelsChanged(object sender,RoutedPropertyChangedEventArgs<double> e)
    {
        if(!loaded)return;
        FirstPercent.Text=$"{FirstVolume.Value:0} %";SecondPercent.Text=$"{SecondVolume.Value:0} %";
        int delay=(int)Delay.Value;
        DelayText.Text=delay==0?"Aucun décalage ajouté":$"Casque {(delay>0?2:1)} retardé de {Math.Abs(delay)} ms";
        session.SetLevels(FirstVolume.Value/100,SecondVolume.Value/100,delay);Save();
    }
    private void Save()
    {
        if(!loaded)return;
        preferences=preferences with {First=Selected(First)?.Choice??preferences.First,Second=Selected(Second)?.Choice??preferences.Second,
            Source=Selected(Source)?.Choice??preferences.Source,FirstVolume=FirstVolume.Value/100,SecondVolume=SecondVolume.Value/100,
            DelayMs=(int)Delay.Value,Dark=DarkTheme.IsChecked==true,Startup=Startup.IsChecked==true};
        try {store.Save(preferences);}catch(Exception e) when(e is IOException or UnauthorizedAccessException) {Report("Vos préférences n’ont pas pu être enregistrées.",e);}
    }
    private void CreateTray()
    {
        var menu=new Forms.ContextMenuStrip();
        menu.Items.Add("Ouvrir DuoSound",null,(_,_)=>Dispatcher.Invoke(()=>{Show();WindowState=WindowState.Normal;Activate();}));
        menu.Items.Add("Écouter ensemble",null,(_,_)=>Dispatcher.Invoke(()=>ShareClick(this,new RoutedEventArgs())));
        menu.Items.Add("Quitter",null,(_,_)=>Dispatcher.Invoke(()=>QuitClick(this,new RoutedEventArgs())));
        using var stream=Application.GetResourceStream(new Uri("pack://application:,,,/Assets/DuoSound.ico"))!.Stream;
        using var icon=new System.Drawing.Icon(stream);
        tray=new Forms.NotifyIcon {Text="DuoSound",Icon=(System.Drawing.Icon)icon.Clone(),Visible=true,ContextMenuStrip=menu};
        tray.DoubleClick+=(_,_)=>Dispatcher.Invoke(()=>{Show();Activate();});
    }
    protected override void OnClosing(CancelEventArgs e)
    {
        if(!exiting&&!smoke) {e.Cancel=true;Hide();tray?.ShowBalloonTip(2500,"DuoSound reste ouvert","Pour arrêter l’application, choisissez Quitter dans la zone de notification.",Forms.ToolTipIcon.Info);}
        base.OnClosing(e);
    }
    internal void RequestExit() => QuitClick(this,new RoutedEventArgs());
    private async void QuitClick(object sender,RoutedEventArgs e)
    {
        if(exiting)return;exiting=true;Save();refreshTimer.Stop();SystemEvents.PowerModeChanged-=PowerChanged;
        if(catalog is not null) {catalog.Changed-=DevicesChanged;catalog.Dispose();}
        session.Faulted-=SessionFaulted;
        await StopAsync("Partage arrêté.");
        if(tray is not null){tray.Visible=false;var icon=tray.Icon;tray.Dispose();icon?.Dispose();}
        Close();Application.Current.Shutdown();
    }
    private void Report(string message,Exception e) {Status.Text=message;Details.Text=$"{DateTimeOffset.Now:O}\n{e.GetType().Name}: {e.Message}";}
    private void StatsClick(object sender,RoutedEventArgs e)
    {
        Details.Text=session.DiagnosticReport();
    }
    private void CopyDiagnosticsClick(object sender,RoutedEventArgs e)
    {
        Details.Text=session.DiagnosticReport();
        try {Clipboard.SetText(Details.Text);}
        catch(System.Runtime.InteropServices.COMException) {Details.Text+="\nLe presse-papiers est occupé. Sélectionnez ce texte puis copiez-le.";}
    }

    private void DismissClick(object sender,RoutedEventArgs e) {Welcome.Visibility=Visibility.Collapsed;preferences=preferences with {Onboarded=true};Save();}
    private void RefreshClick(object sender,RoutedEventArgs e) => RefreshDevices();
    private void ResetDelay(object sender,RoutedEventArgs e) => Delay.Value=0;
    private void SettingsClick(object sender,RoutedEventArgs e) => SettingsPanel.Visibility=SettingsPanel.Visibility==Visibility.Visible?Visibility.Collapsed:Visibility.Visible;
    private void BluetoothClick(object sender,RoutedEventArgs e) => OpenSettings("ms-settings:bluetooth");
    private void SoundClick(object sender,RoutedEventArgs e) => OpenSettings("ms-settings:sound");
    private void OpenSettings(string uri) {try {Process.Start(new ProcessStartInfo(uri){UseShellExecute=true});} catch(Exception error){Report("Ouvrez les paramètres Windows depuis le menu Démarrer.",error);}}
    private void ThemeChanged(object sender,RoutedEventArgs e) {if(!loaded)return;ApplyTheme(DarkTheme.IsChecked==true);Save();}
    internal void CaptureValidationImages(string folder)
    {
        Directory.CreateDirectory(folder);
        foreach(bool dark in new[]{false,true}) {
            ApplyTheme(dark);UpdateLayout();
            var root=(FrameworkElement)Content;
            var bitmap=new System.Windows.Media.Imaging.RenderTargetBitmap((int)root.ActualWidth,(int)root.ActualHeight,96,96,PixelFormats.Pbgra32);
            bitmap.Render(root);
            var encoder=new System.Windows.Media.Imaging.PngBitmapEncoder();
            encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bitmap));
            using var file=File.Create(Path.Combine(folder,dark?"DuoSound-dark.png":"DuoSound-light.png"));encoder.Save(file);
        }
    }
    private void ApplyTheme(bool dark)
    {
        foreach(var pair in new Dictionary<string,string> { ["Background"]=dark?"#111C22":"#F4F6F8",["Surface"]=dark?"#1D2C33":"#FFFFFF",
            ["Ink"]=dark?"#EDF5F4":"#162B32",["Muted"]=dark?"#B7C8CE":"#4D6169",["Line"]=dark?"#5D737C":"#C3CED2"})
            Resources[pair.Key]=new SolidColorBrush((Color)ColorConverter.ConvertFromString(pair.Value));
    }
    private void StartupChanged(object sender,RoutedEventArgs e)
    {
        if(!loaded||changingTheme)return;
        try {
            using var key=Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run");
            if(Startup.IsChecked==true)key.SetValue("DuoSound",$"\"{Environment.ProcessPath}\"");else key.DeleteValue("DuoSound",false);
            Save();
        } catch(Exception error) {
            changingTheme=true;Startup.IsChecked=preferences.Startup;changingTheme=false;
            Report("Impossible de modifier le démarrage automatique.",error);
        }
    }
}
