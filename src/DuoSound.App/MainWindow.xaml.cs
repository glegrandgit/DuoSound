using System.Collections.ObjectModel;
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
public sealed class OutputCard : INotifyPropertyChanged
{
    public EndpointChoice Device { get; }
    public string Id=>Device.Id;
    public string Name=>Device.Name;
    public bool Available { get; set; }
    private bool canAdjust=true;public bool CanAdjust {get=>canAdjust;set {canAdjust=value;Changed(nameof(CanAdjust));}}
    private string state="";private double volume,delay;
    public string State { get=>state;set {state=value;Changed(nameof(State));} }
    public double Volume { get=>volume;set {volume=value;Changed(nameof(Volume));} }
    public double Delay { get=>delay;set {delay=value;Changed(nameof(Delay));} }
    public string VolumeLabel { get; set; }="Volume";
    public string DelayLabel { get; set; }="Ajuster le délai";
    public string DelayExplanation { get; set; }="Retarde ce casque de 0 à 400 ms progressivement ; un grand changement peut prendre plusieurs minutes. Le délai Bluetooth réel n’est pas mesuré.";
    public string TestLabel { get; set; }="Tester";
    public string DiagnosticLabel { get; set; }="Diagnostic";
    public string RemoveLabel { get; set; }="Retirer";
    public OutputCard(EndpointChoice device,double volume,int delay) {Device=device;this.volume=volume;this.delay=delay;}
    public event PropertyChangedEventHandler? PropertyChanged;
    private void Changed(string name)=>PropertyChanged?.Invoke(this,new PropertyChangedEventArgs(name));
    public void RefreshLabels() {foreach(string x in new[]{nameof(VolumeLabel),nameof(DelayLabel),nameof(DelayExplanation),nameof(TestLabel),nameof(DiagnosticLabel),nameof(RemoveLabel)})Changed(x);}
}
public partial class MainWindow : Window
{
    private readonly PreferenceStore store=new(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"DuoSound","settings.json"));
    private readonly ObservableCollection<OutputCard> cards=new();
    private readonly List<OutputPreference> hiddenSavedOutputs=new();
    private AcceptanceWindow? acceptance;
    private string? lastAcceptance;
    private Preferences preferences=new();
    private DeviceCatalog? catalog;
    private readonly AudioSession session=new();
    private readonly SemaphoreSlim lifecycle=new(1,1);
    private readonly DispatcherTimer refreshTimer=new(){Interval=TimeSpan.FromMilliseconds(350)};
    private Forms.NotifyIcon? tray;
    private bool loaded,refreshing,exiting,busy,changingStartup,stopSource;
    private readonly HashSet<string> changedDevices=new(StringComparer.Ordinal);
    private readonly bool smoke;
    public MainWindow(bool smokeTest=false)
    {
        smoke=smokeTest;InitializeComponent();Cards.ItemsSource=cards;
        if(smoke) {Welcome.Visibility=Visibility.Collapsed;Share.IsEnabled=false;Status.Text="Aperçu de validation · appareils simulés";Summary.Text="2 sorties simulées · aucun audio";for(int i=1;i<=2;i++){AddCard(new EndpointChoice($"preview-{i}",$"Casque simulé {i}"),.35,0);cards[^1].State="Exemple · aucune lecture vérifiée";}return;}
        preferences=store.Load();
        Appearance.SelectedIndex=preferences.Outputs is null && preferences.Dark?2:preferences.Appearance switch {"light"=>1,"dark"=>2,_=>0};
        LanguageSelector.SelectedIndex=preferences.Language=="en"?1:0;
        Remember.IsChecked=preferences.RememberOutputs;TrayPreference.IsChecked=preferences.MinimizeToTray;
        Startup.IsChecked=preferences.Startup;DefaultVolume.Value=preferences.DefaultVolume*100;
        Welcome.Visibility=preferences.Onboarded?Visibility.Collapsed:Visibility.Visible;
        if(preferences.RememberOutputs) { var saved=preferences.SavedOutputs(); foreach(var item in saved.Take(2))AddCard(item.Device,Math.Min(.5,item.Volume),item.DelayMs); hiddenSavedOutputs.AddRange(saved.Skip(2)); }
        catalog=new DeviceCatalog();catalog.Changed+=DevicesChanged;
        session.Faulted+=SessionFaulted;session.OutputFaulted+=OutputFailed;
        refreshTimer.Tick+=async (_,_)=> {
            refreshTimer.Stop();
            if(stopSource){stopSource=false;await StopAsync(T("La source a changé. Relancez le partage.","The source changed. Start sharing again."));}
            var list=catalog?.List()??new();
            foreach(var id in changedDevices.ToArray())
                if(session.ActiveIds.Contains(id) && !list.Any(x=>x.Id==id && x.Active))await RemoveActiveAsync(id,T("Un casque a été déconnecté.","A headphone disconnected."));
            changedDevices.Clear();RefreshDevices(true);
        };
        CreateTray();SystemEvents.PowerModeChanged+=PowerChanged;
        loaded=true;ApplyLanguage();ApplyTheme();RefreshDevices();
    }
    private string T(string fr,string en)=>LanguageSelector.SelectedIndex==1?en:fr;
    private void AddCard(EndpointChoice device,double volume,int delay)
    {
        var card=new OutputCard(device,volume*100,delay);card.PropertyChanged+=CardChanged;cards.Add(card);LabelCard(card);
    }
    private void CardChanged(object? sender,PropertyChangedEventArgs e)
    {
        if(!loaded || refreshing || sender is not OutputCard c)return;
        if(e.PropertyName is nameof(OutputCard.Volume) or nameof(OutputCard.Delay))
        {session.SetLevel(c.Id,c.Volume/100,(int)c.Delay);Save();}
    }
    private void RefreshDevices(bool preserveStatus=false)
    {
        if(catalog is null || exiting)return;refreshing=true;
        try {
            var source=SelectedSource()?.Choice??preferences.Source;var list=catalog.List();
            if(!session.Running) {
                var active=list.Where(x=>x.Active).Select(x=>x.Choice).ToArray();
                for(int i=0;i<cards.Count;i++) {
                    var old=cards[i];var resolved=RouteRules.Resolve(old.Device,active);
                    if(resolved is not null && resolved.Id!=old.Id && cards.All(x=>x.Id!=resolved.Id)) {
                        old.PropertyChanged-=CardChanged;
                        var replacement=new OutputCard(resolved,old.Volume,(int)old.Delay);replacement.PropertyChanged+=CardChanged;LabelCard(replacement);cards[i]=replacement;
                    }
                }
            }
            Source.ItemsSource=list;AddChoice.ItemsSource=list.Where(x=>x.Active && cards.All(c=>c.Id!=x.Id)).ToList();
            var choices=list.Where(x=>x.Active).Select(x=>x.Choice).ToArray();
            Source.SelectedItem=list.FirstOrDefault(x=>x.Id==(RouteRules.Resolve(source,choices)?.Id??catalog.DefaultId()));
            if(source?.Id!=SelectedSource()?.Id)SilentSource.IsChecked=false;
            foreach(var card in cards) {
                bool active=list.Any(x=>x.Active && x.Id==card.Id);card.Available=active;
                card.CanAdjust=!(DirectMode.IsChecked==true && card.Id==catalog.DefaultId());
                var snap=session.Snapshot(card.Id);
                card.State=!active?T("Indisponible dans Windows","Unavailable in Windows"):
                    !card.CanAdjust?T("Son direct Windows · volume dans Windows ou sur le casque","Direct Windows audio · adjust volume in Windows or on headphones"):
                    snap?.State=="Running"?T("Flux démarré · écoute à confirmer","Stream started · hearing unconfirmed"):
                    snap?.State=="Failed"?T("Problème de lecture · voir Diagnostic","Playback problem · see Diagnostics"):
                    T("Sortie active dans Windows · à vérifier","Active Windows output · not yet verified");
            }
            if(!preserveStatus && !session.Running)Status.Text=DirectMode.IsChecked==true?T("Choisissez deux casques ; l’un doit être la sortie par défaut Windows.","Choose two headphones; one must be the Windows default output."):cards.Count==0?T("Ajoutez un casque pour commencer.","Add headphones to begin."):T("Choisissez et confirmez la source du son.","Choose and confirm the audio source.");
        } catch(Exception e){Report(T("Impossible d’actualiser les sorties audio.","Unable to refresh audio outputs."),e);}
        finally {refreshing=false;UpdateControls();}
    }
    private Endpoint? SelectedSource()=>Source.SelectedItem as Endpoint;
    private void DevicesChanged(string id,bool important)
    {
        if(exiting)return;
        Dispatcher.BeginInvoke(()=>{
            if(exiting)return;
            if(important && session.Lifecycle.AffectedBy(id)) {if(id=="" || id==session.SourceId)stopSource=true;else changedDevices.Add(id);}
            refreshTimer.Stop();refreshTimer.Start();
        });
    }
    private void SessionFaulted(Exception e)
    {
        if(exiting)return;Dispatcher.BeginInvoke(async ()=>{if(exiting)return;await StopAsync(T("Le partage a été interrompu.","Sharing was interrupted."));Report(Status.Text,e);});
    }
    private void OutputFailed(string id,Exception e)
    {
        if(exiting)return;Dispatcher.BeginInvoke(async ()=>{
            if(exiting)return;
            await RemoveActiveAsync(id,session.ActiveOutputCount>1?T("Une sortie s’est arrêtée. Les autres peuvent continuer.","One output stopped. The others may continue."):T("La dernière sortie s’est arrêtée. Le partage est interrompu.","The last output stopped. Sharing is interrupted."));
            var card=cards.FirstOrDefault(x=>x.Id==id);if(card is not null)card.State=T("Flux interrompu · voir Diagnostic","Stream interrupted · see Diagnostics");
            Details.Text=session.DiagnosticReport();DiagnosticExpander.IsExpanded=true;
        });
    }
    private void PowerChanged(object sender,PowerModeChangedEventArgs e)
    {
        if(exiting||e.Mode==PowerModes.StatusChange)return;
        Dispatcher.BeginInvoke(async ()=>{await StopAsync(T("Partage arrêté après un changement d’alimentation.","Sharing stopped after a power change."));if(e.Mode==PowerModes.Resume)RefreshDevices(true);});
    }
    private async void ShareClick(object sender,RoutedEventArgs e)
    {
        if(busy||exiting)return;
        if(session.Running){await StopAsync(T("Le partage est arrêté.","Sharing stopped."));return;}
        bool direct=DirectMode.IsChecked==true;
        string? sourceId=direct?catalog?.DefaultId():SelectedSource()?.Id;
        if(sourceId is null)return;
        var requests=cards.Where(c=>!direct || c.Id!=sourceId).Select(c=>new OutputRequest(c.Id,c.Volume/100,(int)c.Delay)).ToArray();
        bool silent=direct || SilentSource.IsChecked==true;
        await lifecycle.WaitAsync();
        try {
            if(exiting)return;SetBusy(true);Status.Text=T("Préparation des sorties…","Preparing outputs…");
            var result=await Task.Run(()=>session.Start(sourceId,requests,silent,direct));
            if(result.Failures.Count>0 || result.Started!=(direct?1:2)) { await Task.Run(session.Stop); Status.Text=T("Partage arrêté : les deux casques n’ont pas démarré. Consultez le diagnostic.","Sharing stopped: both headphones did not start. Check diagnostics."); Details.Text=session.DiagnosticReport(); DiagnosticExpander.IsExpanded=true; RefreshDevices(true); return; }
            Status.Text=result.Failures.Count==0?(direct?T("Son direct Windows + une copie · écoute à confirmer.","Direct Windows audio + one copy · hearing unconfirmed."):T("Partage en cours · écoute à confirmer.","Sharing · hearing unconfirmed.")):
                T($"Connexion partielle : {result.Started} sortie(s) démarrée(s), {result.Failures.Count} à vérifier.",$"Partial connection: {result.Started} started, {result.Failures.Count} need attention.");
            foreach(var f in result.Failures){var c=cards.FirstOrDefault(x=>x.Id==f.Id);if(c is not null)c.State=T("Démarrage impossible · voir Diagnostic","Couldn't start · see Diagnostics");}
            Save();RefreshDevices(true);
        } catch(Exception error){Report(T("Impossible de démarrer le partage.","Unable to start sharing."),error);}
        finally {SetBusy(false);lifecycle.Release();}
    }
    private async Task StopAsync(string message)
    {
        await lifecycle.WaitAsync();
        try {SetBusy(true);await Task.Run(session.Stop);Status.Text=message;RefreshDevices(true);}
        catch(Exception e){Report(T("Le partage s’est arrêté avec une erreur.","Sharing stopped with an error."),e);}
        finally {SetBusy(false);lifecycle.Release();}
    }
    private async Task RemoveActiveAsync(string id,string message)
    {
        await lifecycle.WaitAsync();
        try {if(!session.ActiveIds.Contains(id))return;SetBusy(true);await Task.Run(session.Stop);Status.Text=T("Partage arrêté : un casque a été déconnecté ou retiré.","Sharing stopped: a headphone disconnected or was removed.");}
        catch(Exception e){Report(T("Cette sortie n’a pas pu être arrêtée.","The output couldn't be stopped."),e);}
        finally {SetBusy(false);lifecycle.Release();}
    }
    private async void AddClick(object sender,RoutedEventArgs e)
    {
        if(busy||AddChoice.SelectedItem is not Endpoint device)return;
        if(cards.Count>=2){Status.Text=T("Deux casques maximum.","Two headphones maximum.");return;}
        if(cards.Any(x=>x.Id==device.Id)||(DirectMode.IsChecked!=true && device.Id==SelectedSource()?.Id)){Status.Text=T("Choisissez une sortie différente de la source.","Choose an output different from the source.");return;}
        var card=new OutputCard(device.Choice,DefaultVolume.Value,(int)0);
        await lifecycle.WaitAsync();
        try {
            SetBusy(true);
            if(session.Running)await Task.Run(()=>session.AddOutput(new(card.Id,card.Volume/100,(int)card.Delay)));
            AddCard(device.Choice,card.Volume/100,0);Status.Text=T("Casque ajouté.","Headphones added.");Save();RefreshDevices(true);
        } catch(Exception error){Report(T("Impossible d’ajouter cette sortie. Les autres continuent.","Couldn't add this output. Other outputs continue."),error);}
        finally {SetBusy(false);lifecycle.Release();}
    }
    private async void RemoveClick(object sender,RoutedEventArgs e)
    {
        if(busy || (sender as Button)?.Tag is not OutputCard card)return;
        await RemoveActiveAsync(card.Id,T("Casque retiré.","Headphones removed."));
        card.PropertyChanged-=CardChanged;cards.Remove(card);Save();RefreshDevices(true);
    }
    private async void TestClick(object sender,RoutedEventArgs e)
    {
        if(busy || (sender as Button)?.Tag is not OutputCard card)return;
        if(session.Running){Status.Text=T("Arrêtez le partage avant de tester un casque.","Stop sharing before testing headphones.");return;}
        var consent=MessageBox.Show(T("Un court signal sera envoyé à ce casque à faible niveau logiciel. Placez son volume physique à un niveau confortable.","A short signal will be sent to these headphones at low software gain. Set their physical volume comfortably."),"DuoSound",MessageBoxButton.OKCancel,MessageBoxImage.Information);
        if(consent!=MessageBoxResult.OK)return;
        await lifecycle.WaitAsync();
        try {
            SetBusy(true);Status.Text=T("Lecture du signal de test…","Playing the test signal…");
            await Task.Run(async ()=>{
                var b=new AdaptiveBuffer();b.SetVolume(.25);
                using var worker=new EndpointPlaybackWorker(card.Id,b,()=>new WasapiRenderEndpoint(card.Id));
                worker.Start();await worker.Ready.WaitAsync(TimeSpan.FromSeconds(5));
                var samples=new float[AdaptiveBuffer.Rate*2];
                for(int i=0;i<AdaptiveBuffer.Rate;i++){float v=(float)(.16*Math.Sin(i*2*Math.PI*660/AdaptiveBuffer.Rate));samples[i*2]=samples[i*2+1]=v;}
                b.Push(samples,Stopwatch.GetTimestamp());await Task.Delay(1600);b.Clear();
            });
            var heard=MessageBox.Show(T("Avez-vous entendu le son dans ce casque ?","Did you hear the sound in these headphones?"),"DuoSound",MessageBoxButton.YesNo,MessageBoxImage.Question)==MessageBoxResult.Yes;
            session.RecordTest(card.Id,heard);card.State=heard?T("Test confirmé par vous","Test confirmed by you"):T("Son non confirmé · voir Diagnostic","Sound not confirmed · see Diagnostics");
            Status.Text=heard?T("Test confirmé pour ce casque.","Test confirmed for these headphones."):T("Son non confirmé. Vérifiez la connexion et le volume Windows.","Sound not confirmed. Check the connection and Windows volume.");
        } catch(Exception error){session.RecordTest(card.Id,null,error.HResult);Report(T("Impossible de lire le signal de test.","Couldn't play the test signal."),error);}
        finally {SetBusy(false);lifecycle.Release();}
    }
    private void DeviceDiagnosticClick(object sender,RoutedEventArgs e)
    {
        if((sender as Button)?.Tag is not OutputCard card)return;
        var snapshot=session.Snapshot(card.Id);
        var result=snapshot is null?T("Aucune lecture vérifiée. Lancez un test individuel.","No playback verified. Run an individual test."):
            DiagnosticAnalyzer.Assess(snapshot,session.CapturePackets).Observation+" "+DiagnosticAnalyzer.Assess(snapshot,session.CapturePackets).SuggestedAction;
        DiagnosticTitle.Text=card.Name;DiagnosticExplanation.Text=result;Details.Text=session.DiagnosticReport();DiagnosticExpander.IsExpanded=true;DiagnosticExpander.BringIntoView();
    }
    private void SetBusy(bool value){busy=value;Refresh.IsEnabled=!value;AddButton.IsEnabled=!value && cards.Count<2;UpdateControls();}
    private void UpdateControls()
    {
        if(!loaded)return;Share.Content=session.Running?T("Arrêter le partage","Stop sharing"):T("Écouter ensemble","Listen together");
        var outputs=cards.Select(c=>(c.Id,c.Available)).ToArray();
        bool valid=DirectMode.IsChecked==true?TwoHeadphoneRules.CanStartDirect(outputs,catalog?.DefaultId()):
            SelectedSource()?.Active==true && TwoHeadphoneRules.CanStart(outputs,SelectedSource()?.Id,SilentSource.IsChecked==true);
        Share.IsEnabled=!busy && (session.Running||valid);Source.IsEnabled=SilentSource.IsEnabled=DirectMode.IsEnabled=!busy&&!session.Running;
        AddButton.IsEnabled=!busy && cards.Count<2;
        Summary.Text=DirectMode.IsChecked==true && session.Running?T("2 casques · son direct Windows et 1 copie","2 headphones · direct Windows audio and 1 copy"):T($"{cards.Count} casque(s) sélectionné(s) · {session.ActiveOutputCount} sortie(s) active(s)",$"{cards.Count} selected · {session.ActiveOutputCount} active outputs");
        if(tray?.ContextMenuStrip is {} menu){menu.Items[1].Text=Share.Content.ToString();menu.Items[1].Enabled=Share.IsEnabled;}
    }
    private void Save()
    {
        if(!loaded)return;
        bool remember=Remember.IsChecked==true;
        preferences=preferences with {Outputs=remember?cards.Select(c=>new OutputPreference(c.Device,c.Volume/100,(int)c.Delay)).Concat(hiddenSavedOutputs.Where(x=>cards.All(c=>c.Id!=x.Device.Id))).Take(OutputGraph.MaximumOutputs).ToList():new(),
            First=remember?preferences.First:null,Second=remember?preferences.Second:null,Source=SelectedSource()?.Choice??preferences.Source,
            Appearance=Appearance.SelectedIndex switch {1=>"light",2=>"dark",_=>"system"},Language=LanguageSelector.SelectedIndex==1?"en":"fr",
            RememberOutputs=remember,MinimizeToTray=TrayPreference.IsChecked==true,DefaultVolume=DefaultVolume.Value/100,Startup=Startup.IsChecked==true};
        try{store.Save(preferences);}catch(Exception e) when(e is IOException or UnauthorizedAccessException){Report(T("Préférences non enregistrées.","Preferences could not be saved."),e);}
    }
    private void CreateTray()
    {
        var menu=new Forms.ContextMenuStrip();menu.Items.Add("Ouvrir DuoSound",null,(_,_)=>Dispatcher.Invoke(()=>{Show();WindowState=WindowState.Normal;Activate();}));
        menu.Items.Add("Écouter ensemble",null,(_,_)=>Dispatcher.Invoke(()=>ShareClick(this,new RoutedEventArgs())));
        menu.Items.Add("Quitter",null,(_,_)=>Dispatcher.Invoke(()=>QuitClick(this,new RoutedEventArgs())));
        using var stream=Application.GetResourceStream(new Uri("pack://application:,,,/Assets/DuoSound.ico"))!.Stream;using var icon=new System.Drawing.Icon(stream);
        tray=new Forms.NotifyIcon{Text="DuoSound",Icon=(System.Drawing.Icon)icon.Clone(),Visible=true,ContextMenuStrip=menu};
        tray.DoubleClick+=(_,_)=>Dispatcher.Invoke(()=>{Show();Activate();});
    }
    protected override void OnClosing(CancelEventArgs e)
    {
        if(!exiting&&!smoke){e.Cancel=true;if(TrayPreference.IsChecked==true){Hide();tray?.ShowBalloonTip(2000,"DuoSound",T("DuoSound reste ouvert dans la zone de notification.","DuoSound remains in the notification area."),Forms.ToolTipIcon.Info);}else QuitClick(this,new RoutedEventArgs());}
        base.OnClosing(e);
    }
    internal void RequestExit()=>QuitClick(this,new RoutedEventArgs());
    private async void QuitClick(object sender,RoutedEventArgs e)
    {
        if(exiting)return;exiting=true;Save();refreshTimer.Stop();SystemEvents.PowerModeChanged-=PowerChanged;
        if(catalog is not null){catalog.Changed-=DevicesChanged;catalog.Dispose();}
        session.Faulted-=SessionFaulted;session.OutputFaulted-=OutputFailed;
        await StopAsync(T("Partage arrêté.","Sharing stopped."));
        acceptance?.Close();
        if(tray is not null){tray.Visible=false;var icon=tray.Icon;tray.Dispose();icon?.Dispose();}Close();Application.Current.Shutdown();
    }
    private void Report(string message,Exception e){Status.Text=message;Details.Text=$"{e.GetType().Name}: {e.Message}";}
    private string FullDiagnostic()=>session.DiagnosticReport()+((acceptance?.AcceptanceEvidence()??lastAcceptance) is string evidence?"\n\n"+evidence:"");
    private void StatsClick(object sender,RoutedEventArgs e)=>Details.Text=FullDiagnostic();
    private void CopyDiagnosticsClick(object sender,RoutedEventArgs e){Details.Text=FullDiagnostic();try{Clipboard.SetText(Details.Text);}catch(System.Runtime.InteropServices.COMException){Details.Text+="\nLe presse-papiers est occupé.";}}
    private void AcceptanceClick(object sender,RoutedEventArgs e)
    {
        if(acceptance is not null) {acceptance.Activate();return;}
        acceptance=new AcceptanceWindow(session,()=>cards.Count==2,()=>session.Running && session.ActiveOutputCount==(DirectMode.IsChecked==true?1:2),
            index=>{if(index<cards.Count)TestClick(new Button {Tag=cards[index]},new RoutedEventArgs());});
        acceptance.Owner=this;acceptance.Closed+=(_,_)=>{lastAcceptance=acceptance?.AcceptanceEvidence();acceptance=null;};acceptance.Show();
    }
    private void DismissClick(object sender,RoutedEventArgs e){Welcome.Visibility=Visibility.Collapsed;preferences=preferences with {Onboarded=true};Save();}
    private void RefreshClick(object sender,RoutedEventArgs e)=>RefreshDevices();
    private void SelectionChanged(object sender,SelectionChangedEventArgs e){if(!loaded||refreshing)return;SilentSource.IsChecked=false;Save();UpdateControls();}
    private void RoutingModeChanged(object sender,RoutedEventArgs e)
    {if(!loaded)return;SourceCard.Visibility=DirectMode.IsChecked==true?Visibility.Collapsed:Visibility.Visible;RefreshDevices();}
    private void RouteChecked(object sender,RoutedEventArgs e){if(loaded)UpdateControls();}
    private void SettingsClick(object sender,RoutedEventArgs e)=>SettingsPanel.Visibility=SettingsPanel.Visibility==Visibility.Visible?Visibility.Collapsed:Visibility.Visible;
    private void BluetoothClick(object sender,RoutedEventArgs e)=>OpenSettings("ms-settings:bluetooth");
    private void SoundClick(object sender,RoutedEventArgs e)=>OpenSettings("ms-settings:sound");
    private void OpenSettings(string uri){try{Process.Start(new ProcessStartInfo(uri){UseShellExecute=true});}catch(Exception error){Report(T("Ouvrez les paramètres Windows depuis Démarrer.","Open Windows Settings from Start."),error);}}
    private void SettingsChanged(object sender,SelectionChangedEventArgs e){if(!loaded)return;ApplyTheme();ApplyLanguage();Status.Text=session.Running?T("Partage en cours · écoute à confirmer.","Sharing · hearing unconfirmed."):T("Choisissez et confirmez la source du son.","Choose and confirm the audio source.");Save();UpdateControls();}
    private void SettingsToggled(object sender,RoutedEventArgs e){if(loaded)Save();}
    private void DefaultVolumeChanged(object sender,RoutedPropertyChangedEventArgs<double> e){if(loaded)Save();}
    private void StartupChanged(object sender,RoutedEventArgs e)
    {
        if(!loaded||changingStartup)return;
        try {using var key=Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run");if(Startup.IsChecked==true)key.SetValue("DuoSound",$"\"{Environment.ProcessPath}\"");else key.DeleteValue("DuoSound",false);Save();}
        catch(Exception error){changingStartup=true;Startup.IsChecked=preferences.Startup;changingStartup=false;Report(T("Démarrage automatique indisponible.","Login startup unavailable."),error);}
    }
    private void LabelCard(OutputCard c)
    {
        c.VolumeLabel=T("Volume","Volume");c.DelayLabel=T("Ajuster le délai","Adjust delay");
        c.DelayExplanation=T("Retarde ce casque de 0 à 400 ms progressivement ; un grand changement peut prendre plusieurs minutes. Le délai Bluetooth réel n’est pas mesuré.","Gradually delays this output by 0–400 ms; large changes may take several minutes. Bluetooth acoustic delay is not measured.");
        c.TestLabel=T("Tester","Test");c.DiagnosticLabel=T("Diagnostic","Diagnostics");c.RemoveLabel=T("Retirer","Remove");c.RefreshLabels();
    }
    private void ApplyLanguage()
    {
        Tagline.Text=T("Le son se partage.","Sound is better shared.");SettingsButton.Content=T("Paramètres","Settings");WelcomeTitle.Text=T("Bienvenue dans DuoSound","Welcome to DuoSound");
        WelcomeSteps.Text=T("1. Connectez vos casques dans Windows.\n2. Ajoutez-les à votre session.\n3. Choisissez la source puis lancez le partage.","1. Connect headphones in Windows.\n2. Add them to your session.\n3. Select the source and start sharing.");
        BluetoothButton.Content=T("Ouvrir Bluetooth","Open Bluetooth");DismissButton.Content=T("J’ai compris","Got it");SessionTitle.Text=T("Votre session","Your session");
        DevicesTitle.Text=T("Vos casques","Your headphones");DeviceHint.Text=T("Deux casques","Two headphones");AcceptanceButton.Content=T("Vérifier les deux casques","Check both headphones");AddTitle.Text=T("Ajouter un casque","Add headphones");
        AddHint.Text=T("Sélectionnez une sortie active détectée par Windows.","Select an active output detected by Windows.");AddButton.Content=T("+ Ajouter","+ Add");Refresh.Content=T("Actualiser les appareils","Refresh devices");
        DirectMode.Content=T("Utiliser directement le casque de sortie Windows","Use the Windows default headphones directly");
        DirectExplanation.Text=T("Choisissez l’un des deux casques comme sortie par défaut dans Windows. Il reçoit le son directement ; DuoSound envoie une copie au second. Réglez le volume du premier dans Windows ou sur son casque. Les applications envoyées ailleurs peuvent ne pas être partagées ou produire un doublon.","Set one headphone as the Windows default output. It plays directly; DuoSound sends a copy to the other. Adjust the first volume in Windows or on the headphones. Apps routed elsewhere may not be shared or may play twice.");
        SourceExpander.Header=T("Source du son · configuration nécessaire","Audio source · setup required");
        SourceExplanation.Text=T("Cette version utilise une sortie source distincte des casques. Faites jouer le film sur cette sortie et rendez-la silencieuse matériellement. Cette contrainte reste nécessaire tant que le routage sans troisième sortie n’est pas validé.","This version requires a source output distinct from the headphones. Play the film through it and silence it physically. This remains necessary until routing without a third output is validated.");
        SilentLabel.Text=T("Le film joue sur cette source, silencieuse matériellement.","The film plays through this physically silent source.");SourceNote.Text=T("La sourdine Windows peut aussi couper la capture. DuoSound ne modifie pas vos réglages de sortie.","Windows mute can also mute capture. DuoSound does not change your output settings.");SoundButton.Content=T("Ouvrir les paramètres audio","Open sound settings");
        SettingsTitle.Text=T("Paramètres","Settings");AppearanceLabel.Text=T("Apparence","Appearance");LanguageLabel.Text=T("Langue","Language");
        ((ComboBoxItem)Appearance.Items[0]).Content=T("Système","System");((ComboBoxItem)Appearance.Items[1]).Content=T("Clair","Light");((ComboBoxItem)Appearance.Items[2]).Content=T("Sombre","Dark");
        Remember.Content=T("Mémoriser les casques","Remember headphones");Startup.Content=T("Ouvrir DuoSound avec Windows","Open DuoSound at login");TrayPreference.Content=T("Garder DuoSound dans la zone de notification","Keep DuoSound in the notification area");
        DefaultVolumeLabel.Text=T("Volume initial des nouveaux casques","Initial volume for new headphones");SettingsNotes.Text=T("La dérive d’horloge est corrigée automatiquement. Le délai acoustique Bluetooth ne peut pas être mesuré ici. Aucun démarrage automatique du son.","Clock drift is corrected automatically. Bluetooth acoustic delay cannot be measured here. Audio never starts automatically.");
        DiagnosticExpander.Header=T("Diagnostic","Diagnostics");DiagnosticTitle.Text=T("Ce que DuoSound peut vérifier","What DuoSound can verify");DiagnosticExplanation.Text=T("Une sortie active ou des trames soumises ne prouvent pas que le son est entendu. Testez chaque casque et consultez les détails.","An active output or submitted frames do not prove that sound is heard. Test each device and inspect the details.");
        StatsButton.Content=T("Actualiser le diagnostic","Refresh diagnostics");CopyButton.Content=T("Copier le diagnostic","Copy diagnostics");QuitButton.Content=T("Quitter DuoSound","Quit DuoSound");foreach(var c in cards)LabelCard(c);
        if(tray?.ContextMenuStrip is {} menu){menu.Items[0].Text=T("Ouvrir DuoSound","Open DuoSound");menu.Items[2].Text=T("Quitter","Quit");}
    }
    internal void CaptureValidationImages(string folder)
    {
        Directory.CreateDirectory(folder);
        foreach(var theme in new[]{0,2}){Appearance.SelectedIndex=theme;ApplyTheme();UpdateLayout();var root=(FrameworkElement)Content;var bitmap=new System.Windows.Media.Imaging.RenderTargetBitmap((int)root.ActualWidth,(int)root.ActualHeight,96,96,PixelFormats.Pbgra32);bitmap.Render(root);var encoder=new System.Windows.Media.Imaging.PngBitmapEncoder();encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bitmap));using var f=File.Create(Path.Combine(folder,theme==2?"DuoSound-dark.png":"DuoSound-light.png"));encoder.Save(f);}
    }
    private void ApplyTheme()
    {
        bool dark=Appearance.SelectedIndex==2 || (Appearance.SelectedIndex==0 && (Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize","AppsUseLightTheme",1) is int n && n==0));
        foreach(var pair in new Dictionary<string,string>{["Background"]=dark?"#101D22":"#F1F4F5",["Surface"]=dark?"#1C2D32":"#FFFFFF",["Ink"]=dark?"#EFF7F5":"#172B30",["Muted"]=dark?"#B7CDCF":"#4C646A",["Line"]=dark?"#587177":"#C7D3D4",["AccentSoft"]=dark?"#17463F":"#E0F3EF"})Resources[pair.Key]=new SolidColorBrush((Color)ColorConverter.ConvertFromString(pair.Value));
    }
}
