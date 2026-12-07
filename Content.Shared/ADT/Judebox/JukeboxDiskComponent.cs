using Robust.Shared.Prototypes;

namespace Content.Shared.ADT.Audio.Jukebox;

[RegisterComponent]
public sealed partial class JukeboxDiskComponent : Component
{
    [DataField(required: true)]
    public ProtoId<JukeboxListPrototype> TracksCollection;
}
