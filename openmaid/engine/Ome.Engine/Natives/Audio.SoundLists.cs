namespace Ome.Engine.Natives;

/// <summary>
/// The sound manager's numbered lists of sound files: AGE's class PCM (<c>ctx+0xaaa14</c>), whose lists are a vector
/// at <c>+0x528</c>, list n at index n - 1, each a vector of resource ids whose entry 0 holds 0 and no file. Ops 0x1d7
/// and 0x1d8 build them (docs/engine-re.md, "珊海王の円環 against 天結いキャッスルマイスター, triaged"). Native plays a
/// list's file on channel 11 through the PCM's own play (vtable <c>+0x8</c>, 0x48db80 in AGE 4.60B: an id whose top
/// byte is n plays entry <c>id &amp; 0xffffff</c> of list n); the image reads the PCM's pointer only in ops 0x1d6 to
/// 0x1d8, the catalog's load, the engine's start and the sound settings' apply, so the port keeps the lists and plays
/// nothing from them. Process state, as native's: no scene reset or save touches it.
/// </summary>
public sealed partial class Audio
{
    private readonly List<List<int>> _soundLists = new();

    /// <summary>
    /// Op 0x1d7 (pcm_sound_list_reset@0x48aa60 of AGE 4.60B): list <paramref name="list"/> back to its entry 0. A list
    /// past the last is made, with every missing list before it, each holding its entry 0, and the result is the new
    /// count less one; a list that exists, and list 0, give 0; a negative list gives -1.
    /// </summary>
    private const int MaxSoundLists = 256;

    public int ResetSoundList(int list)
    {
        if (list < 0 || list > MaxSoundLists) return -1;
        if (_soundLists.Count <= list - 1)
        {
            while (_soundLists.Count < list) _soundLists.Add([0]);
            return _soundLists.Count - 1;
        }
        if (list >= 1) _soundLists[list - 1].RemoveRange(1, _soundLists[list - 1].Count - 1);
        return 0;
    }

    /// <summary>
    /// Op 0x1d8 (pcm_sound_list_add@0x48a1b0 of AGE 4.60B): <paramref name="file"/> goes into list
    /// <paramref name="list"/>'s first entry after entry 0 that holds 0, and the result is that entry's index; with no
    /// such entry it goes at the end, and the result is <c>list &lt;&lt; 24 | index</c>, the id the PCM's play reads. A
    /// list that does not exist gives -1.
    /// </summary>
    public int AddToSoundList(int list, int file)
    {
        if (list < 1 || list > _soundLists.Count) return -1;
        List<int> entries = _soundLists[list - 1];
        for (int i = 1; i < entries.Count; i++)
        {
            if (entries[i] != 0) continue;
            entries[i] = file;
            return i;
        }
        entries.Add(file);
        return unchecked((entries.Count - 1) | (list << 24));
    }

    /// <summary>List <paramref name="list"/>'s entries, entry 0 first, or null when it does not exist (tests).</summary>
    public IReadOnlyList<int>? SoundList(int list)
        => list >= 1 && list <= _soundLists.Count ? _soundLists[list - 1] : null;
}
