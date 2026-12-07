using System.Linq;
using Content.Shared.ADT.Audio.Jukebox;
using Content.Shared.Containers.ItemSlots;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Containers;
using Robust.Shared.Prototypes;

namespace Content.Shared.Audio.Jukebox;

public abstract partial class SharedJukeboxSystem : EntitySystem
{
    [Dependency] protected SharedAudioSystem Audio = default!;

    [Dependency] protected ItemSlotsSystem ItemSlots = default!;

    public const string DiskSlotId = "music_disk";

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<JukeboxComponent, EntInsertedIntoContainerMessage>(OnDiskInserted);
        SubscribeLocalEvent<JukeboxComponent, EntRemovedFromContainerMessage>(OnDiskRemoved);
    }

    private void OnDiskInserted(Entity<JukeboxComponent> ent, ref EntInsertedIntoContainerMessage args)
    {
        if (args.Container.ID == DiskSlotId)
            OnDiskChanged(ent);
    }

    private void OnDiskRemoved(Entity<JukeboxComponent> ent, ref EntRemovedFromContainerMessage args)
    {
        if (args.Container.ID == DiskSlotId)
            OnDiskChanged(ent);
    }

    protected virtual void OnDiskChanged(Entity<JukeboxComponent> ent) { }

    public bool RequiresDisk(EntityUid uid)
        => TryComp<ItemSlotsComponent>(uid, out var slots) && ItemSlots.TryGetSlot((uid, slots), DiskSlotId, out _);

    public EntityUid? GetInsertedDisk(EntityUid uid) => ItemSlots.GetItemOrNull(uid, DiskSlotId);

    public IEnumerable<JukeboxPrototype> GetAvailableSongs(EntityUid uid)
    {
        if (!RequiresDisk(uid))
            return ProtoMan.EnumeratePrototypes<JukeboxPrototype>().OrderBy(song => song.Name, StringComparer.Ordinal);

        if (!TryComp<JukeboxDiskComponent>(GetInsertedDisk(uid), out var disk) ||
            !ProtoMan.TryIndex(disk.TracksCollection, out var collection))
            return [];

        var songs = new List<JukeboxPrototype>(collection.Jukeboxes.Count);
        foreach (var track in collection.Jukeboxes)
        {
            if (ProtoMan.TryIndex(track, out var song))
                songs.Add(song);
        }

        return songs;
    }

    protected bool IsSongAvailable(EntityUid uid, ProtoId<JukeboxPrototype> id)
        => GetAvailableSongs(uid).Any(song => song.ID == id.Id);

    protected static float ToAudioVolume(JukeboxComponent comp)
    {
        var fraction = (comp.Volume - comp.MinSlider) / (comp.MaxSlider - comp.MinSlider);
        return comp.MinVolume + Math.Clamp(fraction, 0f, 1f) * (comp.MaxVolume - comp.MinVolume);
    }

    /// <summary>
    /// Returns whether or not the given jukebox is currently playing a song.
    /// </summary>
    public bool IsPlaying(Entity<JukeboxComponent?> entity)
    {
        if (!Resolve(entity, ref entity.Comp))
            return false;

        return entity.Comp.AudioStream is { } audio && Audio.IsPlaying(audio);
    }
}
