using System.Linq;
using Content.Client.Audio.Jukebox;
using Content.IntegrationTests.Fixtures;
using Content.Shared.Audio.Jukebox;
using Content.Shared.Containers.ItemSlots;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.GameObjects;
using ServerJukeboxSystem = Content.Server.Audio.Jukebox.JukeboxSystem;

namespace Content.IntegrationTests.Tests.Audio;

public sealed class PortableJukeboxTest : GameTest
{
    [Test]
    public async Task DiscControlsPortableSongsAndEjectionClearsPlayback()
    {
        var map = await Pair.CreateTestMap();
        var jukebox = SEntMan.System<ServerJukeboxSystem>();
        var slots = SEntMan.System<ItemSlotsSystem>();

        await Server.WaitAssertion(() =>
        {
            var player = SEntMan.SpawnEntity("ADTJukeBoxPlayerVintage", map.GridCoords);
            var disc = SEntMan.SpawnEntity("ADTMusicDiskStandard", map.GridCoords);
            var comp = SEntMan.GetComponent<JukeboxComponent>(player);
            Assert.That(jukebox.GetAvailableSongs(player), Is.Empty);
            jukebox.SetSelectedTrack((player, comp), "Constellations");
            Assert.That(jukebox.TryPlay((player, comp)), Is.False);

            Assert.That(slots.TryInsert(player, SharedJukeboxSystem.DiskSlotId, disc, null), Is.True);
            Assert.That(jukebox.GetAvailableSongs(player).Select(song => song.ID), Is.EqualTo(new[]
            {
                "Constellations",
                "Drifting",
                "starlight",
                "sunset",
            }));

            jukebox.SetSelectedTrack((player, comp), "FlipFlap");
            Assert.That(comp.SelectedSongId, Is.Null);
            jukebox.SetSelectedTrack((player, comp), "Constellations");
            Assert.That(jukebox.TryPlay((player, comp)), Is.True);

            Assert.That(slots.TryEject(player, SharedJukeboxSystem.DiskSlotId, null, out var ejected), Is.True);
            Assert.That(ejected, Is.EqualTo(disc));
            Assert.That(comp.SelectedSongId, Is.Null);
            Assert.That(comp.AudioStream, Is.Null);
            Assert.That(jukebox.GetAvailableSongs(player), Is.Empty);
        });
    }

    [Test]
    public async Task StationJukeboxKeepsItsBuiltInLibrary()
    {
        var map = await Pair.CreateTestMap();
        var jukebox = SEntMan.System<ServerJukeboxSystem>();

        await Server.WaitAssertion(() =>
        {
            var player = SEntMan.SpawnEntity("Jukebox", map.GridCoords);
            Assert.That(jukebox.RequiresDisk(player), Is.False);
            Assert.That(jukebox.GetAvailableSongs(player).Select(song => song.ID), Does.Contain("FlipFlap"));
        });
    }
    [Test]
    public async Task ClientCanOpenTheMenu()
    {
        await Client.WaitAssertion(() =>
        {
            using var menu = new JukeboxMenu();
            menu.SetDisk(true, null);
            menu.SetVolumeSlider(0, 100, 50);
            menu.SetSelectedSong(string.Empty, 0);
        });
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task LoopButtonReconcilesUnchangedServerState(bool loopEnabled)
    {
        await Client.WaitAssertion(() =>
        {
            using var menu = new JukeboxMenu();
            var loopButton = menu.FindControl<Button>("LoopButton");
            menu.SetLoopButton(!loopEnabled);
            Assert.That(loopButton.Pressed, Is.EqualTo(!loopEnabled));
            menu.SetLoopButton(loopEnabled);
            Assert.That(loopButton.Pressed, Is.EqualTo(loopEnabled));

            loopButton.Pressed = !loopEnabled;
            menu.SetLoopButton(loopEnabled);
            Assert.That(loopButton.Pressed, Is.EqualTo(loopEnabled));
        });
    }
}
