using Content.Server.Power.Components;
using Content.Server.Power.EntitySystems;
using Content.Shared.Audio.Jukebox;
using Content.Shared.Power;
using Robust.Server.GameObjects;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Components;
using Robust.Shared.Player;
using Robust.Shared.Maths;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Server.Audio.Jukebox;

public sealed partial class JukeboxSystem : SharedJukeboxSystem
{
    [Dependency] private AppearanceSystem _appearanceSystem = default!;
    [Dependency] private IGameTiming _timing = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<JukeboxComponent, JukeboxSelectedMessage>(OnJukeboxSelected);
        SubscribeLocalEvent<JukeboxComponent, JukeboxPlayingMessage>(OnJukeboxPlay);
        SubscribeLocalEvent<JukeboxComponent, JukeboxPauseMessage>(OnJukeboxPause);
        SubscribeLocalEvent<JukeboxComponent, JukeboxStopMessage>(OnJukeboxStop);
        SubscribeLocalEvent<JukeboxComponent, JukeboxSetTimeMessage>(OnJukeboxSetTime);
        SubscribeLocalEvent<JukeboxComponent, JukeboxSetVolumeMessage>(OnJukeboxSetVolume);
        SubscribeLocalEvent<JukeboxComponent, JukeboxToggleLoopMessage>(OnJukeboxToggleLoop);
        SubscribeLocalEvent<JukeboxComponent, JukeboxEjectMessage>(OnJukeboxEject);
        SubscribeLocalEvent<JukeboxComponent, ComponentInit>(OnComponentInit);
        SubscribeLocalEvent<JukeboxComponent, ComponentShutdown>(OnComponentShutdown);

        SubscribeLocalEvent<JukeboxComponent, PowerChangedEvent>(OnPowerChanged);
    }

    private void OnComponentInit(Entity<JukeboxComponent> ent, ref ComponentInit args)
    {
        if (HasComp<ApcPowerReceiverComponent>(ent))
        {
            TryUpdateVisualState(ent.AsNullable());
        }
    }

    private void OnJukeboxPlay(Entity<JukeboxComponent> ent, ref JukeboxPlayingMessage args)
    {
        TryPlay(ent.AsNullable());
    }

    private void OnJukeboxPause(Entity<JukeboxComponent> ent, ref JukeboxPauseMessage args)
    {
        Pause(ent.AsNullable());
    }

    private void OnJukeboxSetTime(Entity<JukeboxComponent> ent, ref JukeboxSetTimeMessage args)
    {
        if (TryComp(args.Actor, out ActorComponent? actorComp))
        {
            var offset = actorComp.PlayerSession.Channel.Ping * 1.5f / 1000f;
            SetTime(ent.AsNullable(), args.SongTime + offset);
        }
    }

    private void OnJukeboxSetVolume(Entity<JukeboxComponent> ent, ref JukeboxSetVolumeMessage args)
    {
        if (!float.IsFinite(args.Volume))
            return;

        var comp = ent.Comp;
        var volume = Math.Clamp(args.Volume, comp.MinSlider, comp.MaxSlider);
        if (MathHelper.CloseTo(comp.Volume, volume))
            return;

        comp.Volume = volume;
        var fraction = (volume - comp.MinSlider) / (comp.MaxSlider - comp.MinSlider);
        var level = (JukeboxVolumeLevel) Math.Clamp((int) (fraction * 5), 0, 4);
        _appearanceSystem.SetData(ent, JukeboxVisuals.VolumeLevel, level);
        Audio.SetVolume(comp.AudioStream, ToAudioVolume(comp));
        Dirty(ent);
    }

    private void OnJukeboxToggleLoop(Entity<JukeboxComponent> ent, ref JukeboxToggleLoopMessage args)
    {
        var comp = ent.Comp;
        comp.LoopEnabled = !comp.LoopEnabled;

        // Recreate the stream so the audio system owns loop position and timed despawn.
        if (TryComp<AudioComponent>(comp.AudioStream, out var audio) &&
            audio.State is AudioState.Playing or AudioState.Paused)
        {
            var length = (float) Audio.GetAudioLength(audio.FileName).TotalSeconds;
            var position = (float) ((audio.PauseTime ?? _timing.CurTime) - audio.AudioStart).TotalSeconds;
            if (audio.Params.Loop && length > 0)
                position %= length;

            var paused = audio.State == AudioState.Paused;
            comp.AudioStream = Audio.Stop(comp.AudioStream);
            if (TryPlay(ent.AsNullable()))
            {
                SetTime(ent.AsNullable(), position);
                if (paused)
                    Pause(ent.AsNullable());
            }
        }

        Dirty(ent);
    }

    private void OnJukeboxEject(Entity<JukeboxComponent> ent, ref JukeboxEjectMessage args)
    {
        if (RequiresDisk(ent) && ItemSlots.TryGetSlot(ent.Owner, DiskSlotId, out var slot))
            ItemSlots.TryEjectToHands(ent.Owner, slot, args.Actor);
    }

    protected override void OnDiskChanged(Entity<JukeboxComponent> ent)
    {
        if (TerminatingOrDeleted(ent))
            return;

        ent.Comp.SelectedSongId = null;
        _appearanceSystem.SetData(ent, JukeboxVisuals.HasDisk, GetInsertedDisk(ent) != null);
        Stop(ent.AsNullable());
    }

    private void OnPowerChanged(Entity<JukeboxComponent> entity, ref PowerChangedEvent args)
    {
        TryUpdateVisualState(entity.AsNullable());

        if (!this.IsPowered(entity.Owner, EntityManager))
        {
            Stop(entity.AsNullable());
        }
    }

    private void OnJukeboxStop(Entity<JukeboxComponent> entity, ref JukeboxStopMessage args)
    {
        Stop(entity.AsNullable());
    }

    private void OnJukeboxSelected(EntityUid uid, JukeboxComponent component, JukeboxSelectedMessage args)
    {
        SetSelectedTrack((uid, component), args.SongId);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<JukeboxComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            if (comp.Selecting)
            {
                comp.SelectAccumulator += frameTime;
                if (comp.SelectAccumulator >= 0.5f)
                {
                    comp.SelectAccumulator = 0f;
                    comp.Selecting = false;

                    TryUpdateVisualState((uid, comp));
                }
            }
        }
    }

    private void OnComponentShutdown(Entity<JukeboxComponent> ent, ref ComponentShutdown args)
    {
        ent.Comp.AudioStream = Audio.Stop(ent.Comp.AudioStream);
    }

    private void DirectSetVisualState(EntityUid uid, JukeboxVisualState state)
    {
        _appearanceSystem.SetData(uid, JukeboxVisuals.VisualState, state);
    }

    private void TryUpdateVisualState(Entity<JukeboxComponent?> ent)
    {
        if (!Resolve(ent, ref ent.Comp))
            return;

        var finalState = JukeboxVisualState.On;

        if (!this.IsPowered(ent, EntityManager))
        {
            finalState = JukeboxVisualState.Off;
        }

        _appearanceSystem.SetData(ent, JukeboxVisuals.VisualState, finalState);
    }

    /// <summary>
    /// Set the selected track of the jukebox to the specified prototype.
    /// </summary>
    public void SetSelectedTrack(Entity<JukeboxComponent?> ent, ProtoId<JukeboxPrototype> track)
    {
        if (!Resolve(ent, ref ent.Comp))
            return;

        if (IsSongAvailable(ent, track) && !Audio.IsPlaying(ent.Comp.AudioStream))
        {
            ent.Comp.SelectedSongId = track;
            DirectSetVisualState(ent, JukeboxVisualState.Select);
            ent.Comp.Selecting = true;
            ent.Comp.AudioStream = Audio.Stop(ent.Comp.AudioStream);
            Dirty(ent);
        }
    }

    /// <summary>
    /// Attempts to play the jukebox's current selected track.
    /// </summary>
    /// <returns>false if no track is selected or the track prototype cannot be found, otherwise true.</returns>
    public bool TryPlay(Entity<JukeboxComponent?> ent)
    {
        if (!Resolve(ent, ref ent.Comp))
            return false;

        if (ent.Comp.SelectedSongId is not {} track || !IsSongAvailable(ent, track))
            return false;

        if (Exists(ent.Comp.AudioStream) && !TerminatingOrDeleted(ent.Comp.AudioStream.Value))
        {
            Audio.SetState(ent.Comp.AudioStream, AudioState.Playing);
        }
        else
        {
            if (!ProtoMan.TryIndex(track, out var jukeboxProto))
            {
                return false;
            }

            var parameters = AudioParams.Default
                .WithMaxDistance(10f)
                .WithVolume(ToAudioVolume(ent.Comp))
                .WithLoop(ent.Comp.LoopEnabled);
            ent.Comp.AudioStream = Audio.PlayPvs(jukeboxProto.Path, ent, parameters)?.Entity;
            Dirty(ent);
        }
        return ent.Comp.AudioStream != null;
    }

    /// <summary>
    /// Stops any track that may currently be playing.
    /// </summary>
    public void Stop(Entity<JukeboxComponent?> entity)
    {
        if (!Resolve(entity, ref entity.Comp, logMissing: false))
            return;

        entity.Comp.AudioStream = Audio.Stop(entity.Comp.AudioStream);
        Dirty(entity);
    }

    /// <summary>
    /// Pauses any track that may currently be playing.
    /// </summary>
    public void Pause(Entity<JukeboxComponent?> entity)
    {
        if (!Resolve(entity, ref entity.Comp, logMissing: false))
            return;

        Audio.SetState(entity.Comp.AudioStream, AudioState.Paused);
    }

    /// <summary>
    /// Sets the playback position within the current audio track.
    /// </summary>
    /// <remarks>
    /// If setting based on user input, you may need to compensate for the player's ping.
    /// </remarks>
    public void SetTime(Entity<JukeboxComponent?> entity, float songTime)
    {
        if (!Resolve(entity, ref entity.Comp))
            return;

        if (!float.IsFinite(songTime) || !TryComp<AudioComponent>(entity.Comp.AudioStream, out var audio))
            return;

        var length = (float) Audio.GetAudioLength(audio.FileName).TotalSeconds;
        Audio.SetPlaybackPosition(entity.Comp.AudioStream, Math.Clamp(songTime, 0, Math.Max(0, length - 0.01f)));
    }
}
