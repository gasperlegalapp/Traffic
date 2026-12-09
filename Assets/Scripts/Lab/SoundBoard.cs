using System.Collections.Generic;
using Traffic.Art;
using UnityEngine;

namespace Traffic.Lab
{
    /// <summary>
    /// Plays the game's sounds (Art/Sounds makes them). Three kinds:
    /// the interface's (a button, a road laid), which are as loud wherever the view is;
    /// things that happen out on the map (a horn, tires, a crash), which the player asked to
    /// hear only "if a player is zoomed into the area they happen but from a full zoom out,
    /// no... it gets louder the closer the view is";
    /// and what goes on all the time (the hum of traffic, birds or crickets, the music).
    /// Everything is plain two-channel sound whose loudness and side are worked out here from
    /// the view: Unity's own distance rules would hear from the camera, which is hundreds of
    /// meters up, and not from the place being looked at.
    /// A recording in Assets/Resources/Audio with a sound's name is played instead of the one
    /// made in code. Nobody but the player has heard any of this.
    /// </summary>
    public sealed class SoundBoard
    {
        /// <summary>The view as close as this, in meters from what it looks at, hears a thing on the map at its full loudness.</summary>
        private const float Near = 70;
        private readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        private readonly Dictionary<string, float> lastPlayed = new Dictionary<string, float>();
        private readonly AudioSource ui, hum, birds, crickets, music;
        private readonly AudioSource[] places = new AudioSource[10];
        private int nextPlace;
        private readonly GameObject root;
        /// <summary>The long sounds are made on another thread, so the game does not wait for them: here as they are finished.</summary>
        private readonly List<SoundClip> finished = new List<SoundClip>();
        private readonly object door = new object();
        private Vector3 target;
        private float dist = 400, yaw;

        public SoundBoard(Transform parent)
        {
            root = new GameObject("Sounds");
            root.transform.SetParent(parent, false);
            ui = Source("Interface", false);
            hum = Source("Traffic", true);
            birds = Source("Birds", true);
            crickets = Source("Crickets", true);
            music = Source("Music", true);
            for (int i = 0; i < places.Length; i++) places[i] = Source("Place " + i, false);
            foreach (string name in Sounds.Shots) clips[name] = Clip(name) ?? Made(Sounds.Make(name));
            // A recording stands in for a long sound at once; the rest are made in the background.
            var toMake = new List<string>();
            foreach (string name in Sounds.Loops)
            {
                AudioClip recorded = Clip(name);
                if (recorded != null) clips[name] = recorded;
                else toMake.Add(name);
            }
            if (toMake.Count > 0)
            {
                var maker = new System.Threading.Thread(() =>
                {
                    foreach (string name in toMake)
                    {
                        SoundClip clip = Sounds.Make(name);
                        lock (door) finished.Add(clip);
                    }
                });
                maker.IsBackground = true;
                maker.Start();
            }
        }

        private AudioSource Source(string name, bool loops)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root.transform, false);
            AudioSource source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = loops;
            source.spatialBlend = 0;
            source.volume = loops ? 0 : 1;
            return source;
        }

        /// <summary>A recording the player has put in place of a sound, if there is one.</summary>
        private static AudioClip Clip(string name)
        {
            return Resources.Load<AudioClip>("Audio/" + name);
        }

        private static AudioClip Made(SoundClip made)
        {
            AudioClip clip = AudioClip.Create(made.Name, made.Data.Length, 1, made.Rate, false);
            clip.SetData(made.Data, 0);
            return clip;
        }

        /// <summary>Not the same sound again within so long: several things happening at once are one sound, not a pile of them.</summary>
        private bool TooSoon(string name, float gap)
        {
            float now = Time.unscaledTime, was;
            if (lastPlayed.TryGetValue(name, out was) && now - was < gap) return true;
            lastPlayed[name] = now;
            return false;
        }

        /// <summary>A sound of the interface: as loud wherever the view is.</summary>
        public void Ui(string name, float loud = 1)
        {
            AudioClip clip;
            if (!clips.TryGetValue(name, out clip) || TooSoon(name, 0.04f)) return;
            ui.PlayOneShot(clip, loud * GameSettings.Effects);
        }

        /// <summary>
        /// A sound from a place on the map. It is heard only with the view close enough (nearer
        /// than far, and louder the nearer) and with the place in or near what the view shows,
        /// and it comes from the side of the screen the place is on.
        /// </summary>
        public void At(string name, double x, double y, float far, float loud = 1, float gap = 0.5f, float after = 0)
        {
            AudioClip clip;
            if (!clips.TryGetValue(name, out clip)) return;
            float zoom = Mathf.Clamp01((far - dist) / (far - Near));
            if (zoom <= 0) return;
            var offset = new Vector3((float)x - target.x, 0, (float)y - target.z);
            // What the view shows reaches about this far from its middle; a little beyond that, and it is out of earshot.
            float reach = 0.5f * dist + 25, away = offset.magnitude;
            float inView = Mathf.Clamp01(1 - (away - reach) / (0.6f * reach));
            float volume = loud * Mathf.Pow(zoom, 1.6f) * inView * GameSettings.Effects;
            if (volume < 0.015f || TooSoon(name, gap)) return;
            AudioSource source = places[nextPlace++ % places.Length];
            source.Stop();
            source.clip = clip;
            source.volume = Mathf.Clamp01(volume);
            // Across the screen is this way on the ground (see LabApp.Pan).
            float across = offset.x * Mathf.Cos(yaw) - offset.z * Mathf.Sin(yaw);
            source.panStereo = Mathf.Clamp(across / reach, -1, 1) * 0.6f;
            // No two quite alike.
            source.pitch = Random.Range(0.94f, 1.06f);
            if (after > 0) source.PlayDelayed(after);
            else source.Play();
        }

        /// <summary>
        /// Once a frame: where the view is, and how loud the sounds that go on all the time
        /// should be. Traffic is how much is moving in view, from 0 to 1; dusk is 0 by day and 1
        /// by night; mode is 0 on a menu, 1 while building and 2 while driving.
        /// </summary>
        public void Frame(Vector3 lookingAt, float distance, float facing, float traffic, float dusk, int mode, bool frozen, float dt)
        {
            target = lookingAt;
            dist = distance;
            yaw = facing;
            lock (door)
            {
                foreach (SoundClip made in finished) clips[made.Name] = Made(made);
                finished.Clear();
            }
            float effects = GameSettings.Effects;
            // The hum of traffic is for a view close enough to see cars as cars; from high up it is all but gone.
            float humZoom = Mathf.Pow(Mathf.Clamp01((1400 - distance) / 1280), 1.3f);
            Keep(hum, "hum", frozen ? 0 : effects * 0.5f * Mathf.Clamp01(traffic) * humZoom, dt);
            // Birds by day and crickets by night, a little nearer when the view is.
            float air = effects * 0.3f * (0.35f + 0.65f * Mathf.Clamp01((1700 - distance) / 1500));
            Keep(birds, "birds", air * (1 - dusk), dt);
            Keep(crickets, "crickets", air * dusk * 0.8f, dt);
            Keep(music, "music", GameSettings.Music * (mode == 0 ? 0.6f : mode == 1 ? 0.32f : 0.2f), dt);
        }

        /// <summary>Bring a sound that goes on all the time toward a loudness, starting it once it is there to play and resting it while it is silent.</summary>
        private void Keep(AudioSource source, string name, float loud, float dt)
        {
            if (source.clip == null)
            {
                AudioClip clip;
                if (!clips.TryGetValue(name, out clip)) return;
                source.clip = clip;
            }
            source.volume = Mathf.MoveTowards(source.volume, Mathf.Clamp01(loud), dt * 0.8f);
            if (source.volume > 0.001f && !source.isPlaying) source.Play();
            else if (source.volume <= 0.001f && loud <= 0 && source.isPlaying) source.Pause();
        }
    }
}
