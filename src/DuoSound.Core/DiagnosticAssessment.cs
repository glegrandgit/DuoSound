namespace DuoSound.Core;

public enum DiagnosticCode
{
    DeviceNotAvailable, EndpointOpenFailed, RenderStartFailed, NoFramesReceived,
    BufferStarvation, BufferOverflow, DriftAtLimit, WindowsAudioServiceUnavailable, GainMuted, RenderSubmittedAwaitingUser, InsufficientEvidence
}
public sealed record DiagnosticAssessment(DiagnosticCode Code, string Certainty,
    string Observation, string SuggestedAction, bool AcousticPlaybackConfirmed);

/// <summary>Classifies only observable evidence. Absence of capture packets can
/// mean silence; frames submitted to Windows do not prove acoustic playback.</summary>
public static class DiagnosticAnalyzer
{
    public static DiagnosticAssessment Assess(EndpointPlaybackSnapshot endpoint, long capturePackets)
    {
        if (endpoint.State == "Failed")
        {
            if (endpoint.FailureHResult is unchecked((int)0x80070490) or unchecked((int)0x88890004))
                return new(DiagnosticCode.DeviceNotAvailable, "observé", "Windows ne peut plus accéder à cette sortie.", "Reconnectez le casque dans Windows, puis réessayez.", false);
            if (endpoint.FailureHResult is unchecked((int)0x88890010))
                return new(DiagnosticCode.WindowsAudioServiceUnavailable, "observé", "Windows indique que le service audio est indisponible.", "Vérifiez le son dans Windows, puis réessayez.", false);
            if (endpoint.Stage == "Start")
                return new(DiagnosticCode.RenderStartFailed, "observé", "Windows a refusé de démarrer le flux de lecture.", "Reconnectez le casque et réessayez. Consultez le code technique si le problème persiste.", false);
            if (endpoint.Stage == "Initialize")
                return new(DiagnosticCode.EndpointOpenFailed, "observé", "La sortie n'a pas pu être initialisée.", "Vérifiez que cette sortie est disponible dans Windows, puis réessayez.", false);
            return new(DiagnosticCode.InsufficientEvidence, "indéterminé", "Le flux de lecture a signalé une erreur.", "Copiez le diagnostic et réessayez après reconnexion.", false);
        }
        if (endpoint.Buffer.TargetGain == 0)
            return new(DiagnosticCode.GainMuted, "observé", "Le volume logiciel de ce casque est à zéro.", "Augmentez doucement le volume de ce casque.", false);
        if (capturePackets > 0 && endpoint.Buffer.WrittenFrames == 0)
            return new(DiagnosticCode.NoFramesReceived, "à vérifier", "Des paquets de capture sont arrivés mais aucune trame n'apparaît dans cette file au moment du relevé.", "Actualisez le diagnostic ; si cela persiste, copiez-le.", false);
        if (endpoint.Buffer.Overflows > 0)
            return new(DiagnosticCode.BufferOverflow, "observé", "Le tampon de cette sortie a débordé au moins une fois.", "Vérifiez sa connexion et réessayez ; si cela persiste, copiez le diagnostic.", false);
        if (endpoint.Buffer.Underflows > 0)
            return new(DiagnosticCode.BufferStarvation, "observé", "Le tampon a manqué de données au moins une fois.", "Vérifiez la source et la connexion, puis réessayez.", false);
        if (Math.Abs(endpoint.Buffer.CorrectionPpm)>=2990)
            return new(DiagnosticCode.DriftAtLimit, "à surveiller", "La correction d’occupation atteint momentanément sa limite. Ce n’est pas une mesure acoustique.", "Actualisez après quelques instants ; si elle reste à la limite, réessayez.", false);
        if (endpoint.StartHResult == 0 && endpoint.Buffer.RenderedFrames > 0 && endpoint.SubmittedFrames > 0)
            return new(DiagnosticCode.RenderSubmittedAwaitingUser, "observé, son non confirmé", "Des trames ont été générées et soumises à Windows.", "Vérifiez à faible volume si vous entendez ce casque.", false);
        return new(DiagnosticCode.InsufficientEvidence, "indéterminé", "Les données disponibles ne permettent pas de conclure.", "Lancez une source audio puis actualisez le diagnostic.", false);
    }
}
