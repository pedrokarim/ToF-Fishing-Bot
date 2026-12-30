using System;

namespace ToF_Fishing_Bot;

internal enum Phase { Waiting, Tracking, Reeling, Result, Restart }
internal enum Command { None, Capture, Dismiss, Restart }

internal sealed class FishingCycle(IAppSettings settings)
{
    internal Phase State { get; private set; }
    long? confirmed, cleared;
    internal bool InitialCheck { get; private set; } = settings.AutoRestart;
    internal bool CheckingResult => State is Phase.Result or Phase.Restart;
    internal string Status => State switch
    {
        Phase.Tracking => "Suivi de la cible",
        Phase.Reeling => "Ferrage en attente",
        Phase.Result => "Attente du résultat",
        Phase.Restart => "Fermeture",
        _ => "Attente des jauges"
    };

    long since;
    long? missingLine, missingFish, visible, missingTrack;

    void Enter(Phase phase, long now)
    {
        InitialCheck = false;
        State = phase;
        confirmed = cleared = null;
        since = now;
        missingLine = missingFish = visible = missingTrack = null;
    }

    internal Command Update(long now, bool fish, bool line, bool track, ResultView result = ResultView.Unknown)
    {
        if (InitialCheck && result == ResultView.Visible)
            Enter(Phase.Result, now);
        bool ready = fish && line && track;
        visible = ready ? visible ?? now : null;
        missingLine = line ? null : missingLine ?? now;
        missingFish = fish ? null : missingFish ?? now;
        missingTrack = track ? null : missingTrack ?? now;
        if (State != Phase.Tracking && now - visible >= 120)
        {
            Enter(Phase.Tracking, now);
            return Command.None;
        }

        switch (State)
        {
            case Phase.Tracking:
                if (now - missingLine >= 400 || now - missingTrack >= 1200 && fish)
                    Enter(Phase.Waiting, now);
                else if (line && now - missingFish >= 350 && now - since >= settings.Delay_LagCompensation)
                    Enter(Phase.Reeling, now);
                break;
            case Phase.Reeling:
                if (fish || !line) Enter(Phase.Waiting, now);
                else if (now - since >= settings.Delay_FishCapture)
                {
                    Enter(settings.AutoRestart ? Phase.Result : Phase.Waiting, now);
                    return Command.Capture;
                }
                break;
            case Phase.Result:
                if (!settings.AutoRestart || now - since > settings.Delay_DismissFishCaptureDialogue + 20000L)
                {
                    Enter(Phase.Waiting, now);
                    break;
                }
                confirmed = result == ResultView.Visible && !line && !fish ? confirmed ?? now : null;
                if (now - confirmed >= 350 && now - since >= settings.Delay_DismissFishCaptureDialogue)
                {
                    Enter(Phase.Restart, now);
                    return Command.Dismiss;
                }
                break;
            case Phase.Restart:
                if (!settings.AutoRestart || now - since > settings.Delay_Restart + 15000L)
                {
                    Enter(Phase.Waiting, now);
                    break;
                }
                cleared = result == ResultView.Absent && !line && !fish ? cleared ?? now : null;
                if (now - cleared >= Math.Max(500, settings.Delay_Restart))
                {
                    Enter(Phase.Waiting, now);
                    return Command.Restart;
                }
                break;
        }
        return Command.None;
    }
}
