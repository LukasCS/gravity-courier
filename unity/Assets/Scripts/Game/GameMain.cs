using System.Collections.Generic;
using GravityCourier.Core;
using UnityEngine;
using CoreInput = GravityCourier.Core.Input;

namespace GravityCourier.Game
{
    /// <summary>
    /// The whole Unity side of the game: loads a level, steps the rule code (Core.Sim) 60 times a second,
    /// moves the sprites to match, plays sounds and draws the text on screen.
    /// All game rules live in Core so they can be tested without Unity.
    /// </summary>
    public sealed class GameMain : MonoBehaviour
    {
        public const int LevelCount = 6;

        public enum Mode { Title, Playing, Watching, LevelDone, AllDone }

        public Mode CurrentMode { get; private set; } = Mode.Title;
        public int LevelIndex { get; private set; }
        public Sim CurrentSim { get; private set; }
        public Level CurrentLevel { get; private set; }

        List<CoreInput> watchRoute;
        int watchStep;
        bool flipQueued;
        readonly List<CoreInput> recorded = new List<CoreInput>();

        Camera cam;
        AudioSource audioSource;
        Sounds sounds;
        SpriteRenderer board, courier;
        readonly List<SpriteRenderer> parcelSprites = new List<SpriteRenderer>();
        Sprite parcelSprite;
        GUIStyle big, small;
        string doneText = "";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (FindFirstObjectByType<GameMain>() == null)
                new GameObject("Gravity Courier").AddComponent<GameMain>();
        }

        public static string LevelName(int index) => $"level{index + 1:00}";

        public static Level LoadLevel(int index)
        {
            var text = Resources.Load<TextAsset>("Levels/" + LevelName(index));
            return Level.Parse(text.text);
        }

        public static List<CoreInput> LoadRoute(int index)
        {
            var text = Resources.Load<TextAsset>("Routes/" + LevelName(index));
            return text == null ? null : Route.Parse(text.text);
        }

        void Awake()
        {
            Time.fixedDeltaTime = 1f / Sim.StepsPerSecond;
            Application.targetFrameRate = 60;
            cam = Camera.main;
            if (cam == null)
            {
                var go = new GameObject("Main Camera");
                go.tag = "MainCamera";
                cam = go.AddComponent<Camera>();
            }
            cam.orthographic = true;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Art.Sky;
            audioSource = gameObject.AddComponent<AudioSource>();
            sounds = new Sounds();
            parcelSprite = Art.ParcelBox();
            board = NewSprite("Board", null, 0);
            courier = NewSprite("Courier", Art.Courier(), 2);
            LoadLevelVisuals(0);
        }

        SpriteRenderer NewSprite(string name, Sprite sprite, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var r = go.AddComponent<SpriteRenderer>();
            r.sprite = sprite;
            r.sortingOrder = order;
            return r;
        }

        void LoadLevelVisuals(int index)
        {
            LevelIndex = index;
            CurrentLevel = LoadLevel(index);
            CurrentSim = new Sim(CurrentLevel);
            board.sprite = Art.Board(CurrentLevel);
            board.transform.position = new Vector3(CurrentLevel.Width / 2f, -CurrentLevel.Height / 2f, 0f);
            foreach (var p in parcelSprites) Destroy(p.gameObject);
            parcelSprites.Clear();
            for (int i = 0; i < CurrentLevel.Parcels.Count; i++)
                parcelSprites.Add(NewSprite("Parcel " + i, parcelSprite, 1));
            cam.transform.position = new Vector3(CurrentLevel.Width / 2f, -CurrentLevel.Height / 2f + 0.8f, -10f);
            cam.orthographicSize = CurrentLevel.Height / 2f + 1.6f;
            Sync();
        }

        /// <summary>Starts a level. With watch set, the route found by the solver plays instead of the keyboard.</summary>
        public void StartLevel(int index, bool watch)
        {
            LoadLevelVisuals(index);
            recorded.Clear();
            flipQueued = false;
            watchRoute = watch ? LoadRoute(index) : null;
            watchStep = 0;
            CurrentMode = watch && watchRoute != null ? Mode.Watching : Mode.Playing;
        }

        void Update()
        {
            switch (CurrentMode)
            {
                case Mode.Title:
                    if (Keys.Pressed(KeyCode.Return) || Keys.Pressed(KeyCode.Space)) StartLevel(BestReachedLevel(), false);
                    if (Keys.Pressed(KeyCode.G)) StartLevel(0, true);
                    break;
                case Mode.Playing:
                case Mode.Watching:
                    if (Keys.FlipPressed()) flipQueued = true;
                    if (Keys.Pressed(KeyCode.R)) StartLevel(LevelIndex, CurrentMode == Mode.Watching);
                    if (Keys.Pressed(KeyCode.G)) StartLevel(LevelIndex, true);
                    if (Keys.Pressed(KeyCode.Escape)) { CurrentMode = Mode.Title; }
                    break;
                case Mode.LevelDone:
                    if (Keys.Pressed(KeyCode.Return) || Keys.Pressed(KeyCode.Space))
                    {
                        if (LevelIndex + 1 < LevelCount) StartLevel(LevelIndex + 1, false);
                        else CurrentMode = Mode.AllDone;
                    }
                    if (Keys.Pressed(KeyCode.R)) StartLevel(LevelIndex, false);
                    if (Keys.Pressed(KeyCode.G)) StartLevel(LevelIndex, true);
                    break;
                case Mode.AllDone:
                    if (Keys.Pressed(KeyCode.Return) || Keys.Pressed(KeyCode.Escape)) CurrentMode = Mode.Title;
                    break;
            }
            Sync();
        }

        void FixedUpdate()
        {
            if (CurrentMode != Mode.Playing && CurrentMode != Mode.Watching) return;
            CoreInput input;
            if (CurrentMode == Mode.Watching)
            {
                input = watchStep < watchRoute.Count ? watchRoute[watchStep] : new CoreInput(0, false);
                watchStep++;
            }
            else
            {
                input = new CoreInput(Keys.Move(), flipQueued);
                recorded.Add(input);
            }
            flipQueued = false;
            var ev = CurrentSim.Step(input);
            Play(ev);
            if (CurrentSim.Finished) FinishLevel();
        }

        void Play(SimEvent ev)
        {
            AudioClip clip = null;
            switch (ev)
            {
                case SimEvent.Flipped: clip = sounds.Flip; break;
                case SimEvent.Picked: clip = sounds.Pick; break;
                case SimEvent.Delivered: clip = sounds.Deliver; break;
                case SimEvent.Died: clip = sounds.Die; break;
                case SimEvent.Finished: clip = sounds.Finish; break;
            }
            if (clip != null) audioSource.PlayOneShot(clip);
        }

        void FinishLevel()
        {
            var s = CurrentSim;
            bool watched = CurrentMode == Mode.Watching;
            string key = LevelName(LevelIndex);
            bool newBest = false;
            if (!watched)
            {
                int best = PlayerPrefs.GetInt("best_" + key, -1);
                if (s.Score() > best)
                {
                    PlayerPrefs.SetInt("best_" + key, s.Score());
                    PlayerPrefs.SetInt("stars_" + key, s.Stars());
                    PlayerPrefs.SetString("route_" + key, Route.Format(recorded));
                    newBest = true;
                }
                PlayerPrefs.SetInt("reached", Mathf.Max(PlayerPrefs.GetInt("reached", 0), LevelIndex + 1));
                PlayerPrefs.Save();
            }
            doneText = $"{CurrentLevel.Name} delivered\n" +
                       $"Time {s.Seconds:0.00} s (par {CurrentLevel.ParSeconds} s)   Deaths {s.Deaths}   Flips {s.Flips}\n" +
                       $"Stars {new string('*', s.Stars())}   Score {s.Score()}" + (newBest ? "   new best" : "") +
                       (watched ? "\n(this was the route found by the solver)" : "") +
                       "\nEnter: next level   R: try again   G: watch the solver's route";
            CurrentMode = Mode.LevelDone;
        }

        static int BestReachedLevel() => Mathf.Clamp(PlayerPrefs.GetInt("reached", 0), 0, LevelCount - 1);

        static Vector3 World(int subX, int subY) => new Vector3(subX / (float)Level.Sub, -subY / (float)Level.Sub, 0f);

        /// <summary>Moves the sprites to where the rule code says things are.</summary>
        void Sync()
        {
            var s = CurrentSim;
            if (s == null) return;
            courier.transform.position = World(s.X + Sim.BodyW / 2, s.Y + Sim.BodyH / 2);
            courier.flipY = s.GravityDir < 0;
            courier.flipX = s.Facing < 0;
            for (int i = 0; i < parcelSprites.Count; i++)
            {
                var r = parcelSprites[i];
                if (s.Delivered[i])
                {
                    var (dx, dy) = CurrentLevel.Drops[i % CurrentLevel.Drops.Count];
                    r.transform.position = new Vector3(dx + 0.5f, -dy - 0.5f, 0f);
                    r.color = new Color(1f, 1f, 1f, 0.45f);
                }
                else if (s.Carrying == i)
                {
                    // carried above the head, on the side away from the current gravity
                    r.transform.position = World(s.X + Sim.BodyW / 2, s.Y + Sim.BodyH / 2) + new Vector3(0f, 0.7f * s.GravityDir, 0f);
                    r.color = Color.white;
                }
                else
                {
                    var (px, py) = CurrentLevel.Parcels[i];
                    r.transform.position = new Vector3(px + 0.5f, -py - 0.5f, 0f);
                    r.color = Color.white;
                }
            }
        }

        void OnGUI()
        {
            if (big == null)
            {
                big = new GUIStyle(GUI.skin.label) { fontSize = 32, alignment = TextAnchor.MiddleCenter, wordWrap = true };
                small = new GUIStyle(GUI.skin.label) { fontSize = 18, alignment = TextAnchor.UpperLeft };
                big.normal.textColor = small.normal.textColor = Color.white;
            }
            var s = CurrentSim;
            float w = Screen.width, h = Screen.height;
            switch (CurrentMode)
            {
                case Mode.Title:
                    Shade();
                    GUI.Label(new Rect(0, h * 0.2f, w, h * 0.6f),
                        "GRAVITY COURIER\n\nCarry every parcel to the green drop zone.\n" +
                        "Left/Right or A/D: run    Space/Up/W: flip gravity (only when standing)\n" +
                        "R: restart level    G: watch the solver's route    Esc: this screen\n\n" +
                        "Press Enter to start", big);
                    break;
                case Mode.Playing:
                case Mode.Watching:
                    GUI.Label(new Rect(16, 8, w - 32, 30),
                        $"{LevelIndex + 1}/{LevelCount} {CurrentLevel.Name}    time {s.Seconds:0.0} s / par {CurrentLevel.ParSeconds} s    " +
                        $"parcels {s.DeliveredCount}/{CurrentLevel.Parcels.Count}    deaths {s.Deaths}" +
                        (CurrentMode == Mode.Watching ? "    WATCHING THE SOLVER'S ROUTE" : ""), small);
                    break;
                case Mode.LevelDone:
                    Shade();
                    GUI.Label(new Rect(0, h * 0.2f, w, h * 0.6f), doneText, big);
                    break;
                case Mode.AllDone:
                    Shade();
                    int total = 0, stars = 0;
                    for (int i = 0; i < LevelCount; i++)
                    {
                        total += Mathf.Max(0, PlayerPrefs.GetInt("best_" + LevelName(i), 0));
                        stars += PlayerPrefs.GetInt("stars_" + LevelName(i), 0);
                    }
                    GUI.Label(new Rect(0, h * 0.25f, w, h * 0.5f),
                        $"All {LevelCount} routes delivered\nBest scores add up to {total}\nStars {stars} of {LevelCount * 3}\n\nEnter: title screen", big);
                    break;
            }
        }

        static void Shade()
        {
            var old = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.6f);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = old;
        }
    }
}
