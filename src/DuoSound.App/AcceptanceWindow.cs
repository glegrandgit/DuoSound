using System.Diagnostics;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace DuoSound.Desktop;

/// <summary>User observations are kept distinct from transport counters. No audio is recorded.</summary>
public sealed class AcceptanceWindow : Window
{
    private readonly AudioSession session;
    private readonly Func<bool> twoSelected,sharingValid;
    private readonly Action<int> test;
    private readonly ComboBox heardA=Answer(),heardB=Answer(),together=Answer();
    private readonly CheckBox echo=new(){Content="Écho ou son doublé"};
    private readonly CheckBox delay=new(){Content="Décalage audible"};
    private readonly CheckBox distortion=new(){Content="Distorsion ou grésillement"};
    private readonly CheckBox dropout=new(){Content="Coupures"};
    private readonly CheckBox noIssue=new(){Content="Aucun de ces problèmes constaté"};
    private readonly TextBlock status=new(){TextWrapping=TextWrapping.Wrap};
    private readonly DispatcherTimer timer=new(){Interval=TimeSpan.FromSeconds(1)};
    private readonly Stopwatch watch=new();
    private int targetMinutes;
    private long startingGeneration;
    private string timing="NOT TESTED";
    public AcceptanceWindow(AudioSession session,Func<bool> twoSelected,Func<bool> sharingValid,Action<int> test)
    {
        this.session=session;this.twoSelected=twoSelected;this.sharingValid=sharingValid;this.test=test;
        Title="Vérification des deux casques";Width=620;Height=760;MinWidth=460;MinHeight=500;
        WindowStartupLocation=WindowStartupLocation.CenterOwner;
        var panel=new StackPanel {Margin=new Thickness(24)};
        panel.Children.Add(new TextBlock {Text="Vérifier les deux casques",FontSize=23,FontWeight=FontWeights.SemiBold});
        panel.Children.Add(Text("Les tests individuels fonctionnent avant le partage. Placez chaque volume physique à un niveau confortable. Aucun microphone n’est utilisé."));
        panel.Children.Add(Question("1. Casque 1 : avez-vous entendu le signal seul ?",heardA,()=>test(0)));
        panel.Children.Add(Question("2. Casque 2 : avez-vous entendu le signal seul ?",heardB,()=>test(1)));
        panel.Children.Add(Text("3. Revenez à DuoSound, démarrez le partage et lancez un film ou une musique. Dans le mode direct, l’un des deux casques doit être la sortie Windows par défaut."));
        panel.Children.Add(Question("4. Entendez-vous le même son simultanément dans les deux casques ?",together,null));
        panel.Children.Add(Text("5. Que constatez-vous pendant l’écoute ? Cochez seulement ce que vous avez vérifié."));
        foreach(var box in new[]{echo,delay,distortion,dropout,noIssue}){box.Margin=new Thickness(0,3,0,3);panel.Children.Add(box);}
        panel.Children.Add(Text("6. Pour un essai de stabilité, laissez le partage et le film en cours pendant 30 minutes ou 2 heures. Le chronomètre vérifie seulement la durée et l’état logiciel ; il ne peut pas vérifier ce que vous entendez."));
        var buttons=new WrapPanel();
        foreach(var (label,minutes) in new[]{("Démarrer 30 minutes",30),("Démarrer 2 heures",120)}) {var b=new Button {Content=label,Margin=new Thickness(0,0,8,8),Padding=new Thickness(12,8,12,8)};b.Click+=(_,_)=>Begin(minutes);buttons.Children.Add(b);}
        var cancel=new Button{Content="Arrêter le chronomètre",Margin=new Thickness(0,0,8,8),Padding=new Thickness(12,8,12,8)};cancel.Click+=(_,_)=>End("INTERRUPTED");buttons.Children.Add(cancel);panel.Children.Add(buttons);
        status.Text="Chronomètre : non lancé.";panel.Children.Add(status);
        panel.Children.Add(Text("7. Copiez le diagnostic après votre essai. Les réponses d’écoute sont vos déclarations ; les compteurs sont des observations logicielles. Aucun fichier audio n’est enregistré."));
        var copy=new Button{Content="Copier le diagnostic et mes réponses",Padding=new Thickness(12,8,12,8),HorizontalAlignment=HorizontalAlignment.Left};copy.Click+=(_,_)=>{try{Clipboard.SetText(CombineReport(session.DiagnosticReport()));status.Text="Diagnostic copié.";}catch(System.Runtime.InteropServices.COMException){status.Text="Le presse-papiers est occupé. Réessayez.";}};panel.Children.Add(copy);
        Content=new ScrollViewer{Content=panel,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        timer.Tick+=(_,_)=>Tick();Closed+=(_,_)=>{if(watch.IsRunning)End("INTERRUPTED");timer.Stop();};
    }
    private static ComboBox Answer(){var c=new ComboBox{MinWidth=150,Margin=new Thickness(0,4,8,4)};c.Items.Add("Non vérifié");c.Items.Add("Oui");c.Items.Add("Non");c.SelectedIndex=0;return c;}
    private static TextBlock Text(string text)=>new(){Text=text,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,14,0,6)};
    private static FrameworkElement Question(string text,ComboBox response,Action? play)
    {
        var p=new StackPanel();p.Children.Add(Text(text));var row=new WrapPanel();row.Children.Add(response);
        if(play is not null){var b=new Button{Content="Écouter le signal",Padding=new Thickness(12,6,12,6),Margin=new Thickness(0,4,0,4)};b.Click+=(_,_)=>play();row.Children.Add(b);}p.Children.Add(row);return p;
    }
    private static string Value(ComboBox c)=>c.SelectedIndex switch {1=>"YES",2=>"NO",_=>"NOT TESTED"};
    private void Begin(int minutes)
    {
        if(!twoSelected() || !sharingValid()) {status.Text="Démarrez d’abord les deux sorties et un film ou une musique.";return;}
        startingGeneration=session.SessionGeneration;targetMinutes=minutes;timing="IN PROGRESS";watch.Restart();timer.Start();Tick();
    }
    private void Tick()
    {
        if(!sharingValid() || session.SessionGeneration!=startingGeneration) {End("INTERRUPTED");status.Text="Essai interrompu : les deux sorties ne sont plus actives.";return;}
        if(watch.Elapsed>=TimeSpan.FromMinutes(targetMinutes)) {End("DURATION COMPLETE - USER EVALUATION REQUIRED");status.Text="Durée atteinte. Indiquez vos observations d’écoute puis copiez le diagnostic.";return;}
        status.Text=$"Écoute en cours : {watch.Elapsed:hh\\:mm\\:ss} / {targetMinutes} minutes. La stabilité audible doit être confirmée par vous.";
    }
    private void End(string result) {if(!watch.IsRunning)return;watch.Stop();timer.Stop();timing=result;status.Text="Chronomètre arrêté ; cela ne confirme pas la qualité sonore.";}
    public string CombineReport(string objective)=>objective+"\n\n"+AcceptanceEvidence();
    public string AcceptanceEvidence()
    {
        var responses=new {Scope="User-reported observations; not proof of objective acoustic measurement",Headphone1Alone=Value(heardA),Headphone2Alone=Value(heardB),BothSimultaneously=Value(together),EchoOrDuplicate=echo.IsChecked==true,Delay=delay.IsChecked==true,Distortion=distortion.IsChecked==true,Dropouts=dropout.IsChecked==true,NoIssueReported=noIssue.IsChecked==true,Timing=timing,TargetMinutes=targetMinutes,ElapsedSeconds=(long)watch.Elapsed.TotalSeconds,AcousticStability="USER ASSESSMENT REQUIRED"};
        return "USER ACCEPTANCE (not automated verification)\n"+JsonSerializer.Serialize(responses,new JsonSerializerOptions{WriteIndented=true});
    }
}
