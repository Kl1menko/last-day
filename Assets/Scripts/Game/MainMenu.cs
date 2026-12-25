using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using Random = UnityEngine.Random;

namespace Front.Game
{
    /// <summary>
    /// The loading screen and the main menu over the game. While either is open the battle stands still and is silent.
    /// Looks live in Menu.uss.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class MainMenu : MonoBehaviour
    {
        [Serializable]
        public struct News
        {
            public Texture2D Picture;
            public string Title, Text;
        }

        private const string NameKey = "front.name", MusicKey = "front.music", VolumeKey = "front.volume", MinutesKey = "front.minutes";
        private const float FirstLoading = 4.5f, NextLoading = 5f, SkipAfter = 0.8f;
        private const float NewsTime = 7f;
        private const string Author = "SerhiiP";
        private const float MusicVolume = 0.55f;
        private const int Steps = 10;
        private static readonly int[] Minutes = { 1, 2, 3, 5, 10 };
        private static readonly Color Light = new Color(0.89f, 0.87f, 0.84f), Dim = new Color(0.68f, 0.68f, 0.67f);

        [SerializeField] private DuelGame game;
        [SerializeField] private StyleSheet styles;
        [SerializeField] private Texture2D background, logo, avatar;
        [SerializeField] private Texture2D[] loadingArts;
        [SerializeField] private News[] news;
        [SerializeField] private AudioClip music;

        private VisualElement root, screen, panel, art, fill;
        private Label percent;
        private AudioSource tune, clicks;
        private int lastArt = -1, lastQuote = -1, slide;
        private float slideAt, shownAt, tuneVolume;
        private bool loading, open, played;
        private int cameraMask;
        private Label confirming;
        private string confirmed;

        private void Awake()
        {
            tune = Voice(true);
            tune.clip = music;
            clicks = Voice(false);
            if (Camera.main != null) cameraMask = Camera.main.cullingMask;
            game.PlanningSeconds = PlayerPrefs.GetInt(MinutesKey, Mathf.RoundToInt(game.PlanningSeconds / 60f)) * 60f;
        }

        private void OnEnable()
        {
            root = GetComponent<UIDocument>().rootVisualElement;
            root.styleSheets.Add(styles);
            root.AddToClassList("menu-root");
            root.pickingMode = PickingMode.Ignore;
            game.MatchStarted += OnMatchStarted;
            game.MenuAsked += Open;
        }

        private void OnDisable()
        {
            game.MatchStarted -= OnMatchStarted;
            game.MenuAsked -= Open;
            Hold(false);
        }

        private void Start()
        {
            game.Sound.MusicLevel = Level(MusicKey);
            game.Sound.Loudness = Level(VolumeKey);
            StartCoroutine(Load(FirstLoading, Open));
        }

        // Loading

        private IEnumerator Load(float seconds, Action then)
        {
            loading = true;
            Hold(true);
            BuildLoading();
            float started = Time.realtimeSinceStartup;
            // The picture must be on the screen before the long work begins.
            yield return null;
            yield return null;
            Progress(0.15f);
            yield return null;
            game.StartMatch();
            float ready = Time.realtimeSinceStartup;
            float left = Mathf.Max(1.2f, seconds - (ready - started));
            for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / left)
            {
                Progress(Mathf.Lerp(0.4f, 1f, Mathf.SmoothStep(0f, 1f, t)));
                if (Time.realtimeSinceStartup - ready > SkipAfter && AnyKey()) break;
                yield return null;
            }
            Progress(1f);
            yield return null;
            loading = false;
            then();
        }

        private static bool AnyKey() =>
            Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame || Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;

        private void BuildLoading()
        {
            root.Clear();
            screen = Box("screen loading");
            art = Picture("art", loadingArts[lastArt = Other(loadingArts.Length, lastArt)]);
            screen.Add(art);
            screen.Add(Box("floor"));
            Quotes.Quote quote = Quotes.At(lastQuote = Other(Quotes.Count, lastQuote));
            VisualElement words = Box("quote");
            words.Add(Text("quote-text", quote.Text));
            words.Add(Text("quote-author", quote.Author));
            words.Add(Text("quote-source", quote.Source));
            screen.Add(words);
            VisualElement line = Box("progress-line");
            line.Add(Text("progress-text", "Завантаження"));
            percent = Text("progress-text", "0 %");
            line.Add(percent);
            screen.Add(line);
            VisualElement track = Box("progress");
            fill = Box("progress-fill");
            track.Add(fill);
            screen.Add(track);
            root.Add(screen);
            shownAt = Time.unscaledTime;
        }

        private void Progress(float part)
        {
            fill.style.width = Length.Percent(part * 100f);
            percent.text = $"{Mathf.RoundToInt(part * 100f)} %";
        }

        private static int Other(int count, int last)
        {
            if (count < 2 || last < 0) return Random.Range(0, count);
            return (last + Random.Range(1, count)) % count;
        }

        // Menu

        public void Open()
        {
            if (loading || open) return;
            open = true;
            Hold(true);
            Build();
        }

        private void Close()
        {
            open = false;
            root.Clear();
            Hold(false);
        }

        private void OnMatchStarted()
        {
            if (open) Close();
        }

        private void NewGame()
        {
            open = false;
            played = true;
            StartCoroutine(Load(NextLoading, Close));
        }

        private void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        /// <summary>The battle stands still, is not drawn and is not heard.</summary>
        private void Hold(bool on)
        {
            game.Paused = on;
            Time.timeScale = on ? 0f : 1f;
            AudioListener.pause = on;
            if (Camera.main != null) Camera.main.cullingMask = on ? 0 : cameraMask;
        }

        private void Build()
        {
            root.Clear();
            confirming = null;
            screen = Box("screen menu");
            art = Picture("art", background);
            screen.Add(art);
            screen.Add(Box("shade"));
            screen.Add(Picture("logo", logo));

            VisualElement list = Box("items");
            bool running = played && !game.IsOver;
            if (running) list.Add(Item(IconKind.Play, "Продовжити", true, Close));
            list.Add(Item(IconKind.Play, "Нова гра", !running, running ? Twice("Почати спочатку?", NewGame) : _ => NewGame()));
            list.Add(Soon(IconKind.Folder, "Завантажити"));
            list.Add(Item(IconKind.Gear, "Налаштування", false, ShowSettings));
            list.Add(Soon(IconKind.Puzzle, "Доповнення"));
            list.Add(Item(IconKind.Info, "Автори", false, ShowAuthors));
            list.Add(Item(IconKind.Power, "Вихід", false, running ? Twice("Точно вийти?", Quit) : _ => Quit()));
            screen.Add(list);

            screen.Add(Profile());
            if (news.Length > 0) screen.Add(NewsCard());
            screen.Add(Text("version", "v" + Application.version));
            panel = Box("panel-place");
            panel.pickingMode = PickingMode.Ignore;
            screen.Add(panel);
            root.Add(screen);
            shownAt = Time.unscaledTime;
        }

        private VisualElement Item(IconKind icon, string caption, bool first, Action action) => Item(icon, caption, first, _ => action());

        private VisualElement Item(IconKind icon, string caption, bool first, Action<Label> action)
        {
            VisualElement item = Box(first ? "item item-first" : "item");
            item.Add(new Icon(icon, first ? Light : Dim));
            Label label = Text("item-text", caption);
            item.Add(label);
            item.AddManipulator(new Clickable(() =>
            {
                Click();
                action(label);
            }));
            return item;
        }

        /// <summary>A match cannot be kept yet, so leaving it needs a second click.</summary>
        private Action<Label> Twice(string question, Action action) => label =>
        {
            if (confirming == label)
            {
                action();
                return;
            }
            if (confirming != null) confirming.text = confirmed;
            confirming = label;
            confirmed = label.text;
            label.text = question;
        };

        private static VisualElement Soon(IconKind icon, string caption)
        {
            VisualElement item = Box("item item-off");
            item.Add(new Icon(icon, Dim));
            item.Add(Text("item-text", caption));
            item.Add(Text("soon", "згодом"));
            return item;
        }

        private VisualElement Profile()
        {
            VisualElement chip = Box("profile");
            chip.Add(Picture("avatar", avatar));
            chip.Add(Text("profile-name", PlayerName));
            chip.Add(new Icon(IconKind.Down, Dim));
            chip.AddManipulator(new Clickable(() =>
            {
                Click();
                ShowProfile();
            }));
            return chip;
        }

        private static string PlayerName => PlayerPrefs.GetString(NameKey, Author);

        private VisualElement NewsCard()
        {
            VisualElement place = Box("news-place");
            VisualElement card = Box("news");
            VisualElement picture = Picture("news-picture", news[slide].Picture);
            card.Add(picture);
            card.Add(Box("news-floor"));
            Label title = Text("news-title", ""), text = Text("news-text", "");
            card.Add(title);
            card.Add(text);
            var arrow = new Icon(IconKind.Move, Light);
            arrow.AddToClassList("news-arrow");
            card.Add(arrow);
            place.Add(card);
            VisualElement dots = Box("dots");
            for (int i = 0; i < news.Length; i++) dots.Add(Box("dot"));
            place.Add(dots);

            void Turn(int to)
            {
                slide = to % news.Length;
                slideAt = Time.unscaledTime;
                picture.style.backgroundImage = news[slide].Picture;
                title.text = news[slide].Title;
                text.text = news[slide].Text;
                for (int i = 0; i < news.Length; i++) dots[i].EnableInClassList("dot-now", i == slide);
            }
            Turn(slide);
            card.AddManipulator(new Clickable(() =>
            {
                Click();
                Turn(slide + 1);
            }));
            card.schedule.Execute(() =>
            {
                if (Time.unscaledTime - slideAt > NewsTime) Turn(slide + 1);
            }).Every(300);
            return place;
        }

        // Panels of the menu

        private VisualElement Panel(string title)
        {
            panel.Clear();
            VisualElement card = Box("menu-panel");
            card.Add(Text("menu-panel-title", title));
            VisualElement body = Box("menu-panel-body");
            card.Add(body);
            VisualElement close = Box("menu-button");
            close.Add(Text("menu-button-text", "Готово"));
            close.AddManipulator(new Clickable(() =>
            {
                Click();
                panel.Clear();
            }));
            card.Add(close);
            panel.Add(card);
            return body;
        }

        private void ShowSettings()
        {
            VisualElement body = Panel("Налаштування");
            body.Add(Scale("Загальна гучність", VolumeKey, value => game.Sound.Loudness = value));
            body.Add(Scale("Музика", MusicKey, value => game.Sound.MusicLevel = value));
            body.Add(Choice("Час на план ходу", Array.ConvertAll(Minutes, m => m + " хв"), Array.IndexOf(Minutes, Mathf.RoundToInt(game.PlanningSeconds / 60f)), i =>
            {
                game.PlanningSeconds = Minutes[i] * 60f;
                PlayerPrefs.SetInt(MinutesKey, Minutes[i]);
            }));
            body.Add(Choice("Екран", new[] { "Повний", "Вікно" }, Screen.fullScreen ? 0 : 1, i => Screen.fullScreen = i == 0));
        }

        private void ShowAuthors()
        {
            VisualElement body = Panel("Автори");
            body.Add(Text("credit", "Задум, правила, зображення меню"));
            body.Add(Text("credit-name", Author));
            body.Add(Text("credit", "Код, моделі та звуки бою"));
            body.Add(Text("credit-name", "зроблено разом із Claude"));
            body.Add(Text("credit", "Музика наприкінці матчу"));
            body.Add(Text("credit-name", "ivan_luzan"));
            body.Add(Text("credit", "Звук гусениць"));
            body.Add(Text("credit-name", "u_3rdmeaw7un"));
        }

        private void ShowProfile()
        {
            VisualElement body = Panel("Гравець");
            body.Add(Text("credit", "Імʼя"));
            var field = new TextField { value = PlayerName, maxLength = 16 };
            field.AddToClassList("name-field");
            field.RegisterValueChangedCallback(change =>
            {
                string name = change.newValue.Trim();
                if (name.Length == 0) return;
                PlayerPrefs.SetString(NameKey, name);
                screen.Q<Label>(className: "profile-name").text = name;
            });
            body.Add(field);
        }

        private static float Level(string key) => PlayerPrefs.GetInt(key, Steps) / (float)Steps;

        private VisualElement Scale(string caption, string key, Action<float> apply)
        {
            VisualElement row = Box("setting");
            row.Add(Text("setting-name", caption));
            VisualElement bar = Box("scale");
            void Show(int value)
            {
                for (int i = 0; i <= Steps; i++) bar[i].EnableInClassList("mark-on", i > 0 && i <= value);
            }
            // The first mark is silence.
            for (int i = 0; i <= Steps; i++)
            {
                int value = i;
                VisualElement mark = Box(i == 0 ? "mark mark-zero" : "mark");
                mark.Add(Box("mark-body"));
                mark.AddManipulator(new Clickable(() =>
                {
                    PlayerPrefs.SetInt(key, value);
                    apply(value / (float)Steps);
                    Show(value);
                    Click();
                }));
                bar.Add(mark);
            }
            Show(PlayerPrefs.GetInt(key, Steps));
            row.Add(bar);
            return row;
        }

        private VisualElement Choice(string caption, string[] names, int now, Action<int> apply)
        {
            VisualElement row = Box("setting");
            row.Add(Text("setting-name", caption));
            VisualElement bar = Box("choice");
            for (int i = 0; i < names.Length; i++)
            {
                int index = i;
                VisualElement option = Box("option");
                option.Add(Text("option-text", names[i]));
                option.EnableInClassList("option-on", i == now);
                option.AddManipulator(new Clickable(() =>
                {
                    for (int k = 0; k < names.Length; k++) bar[k].EnableInClassList("option-on", k == index);
                    apply(index);
                    Click();
                }));
                bar.Add(option);
            }
            row.Add(bar);
            return row;
        }

        private void Update()
        {
            bool heard = open || loading;
            tuneVolume = Mathf.MoveTowards(tuneVolume, heard ? 1f : 0f, Time.unscaledDeltaTime * (heard ? 0.6f : 0.9f));
            tune.volume = tuneVolume * MusicVolume * game.Sound.MusicLevel;
            if (tuneVolume > 0f && !tune.isPlaying) tune.Play();
            else if (tuneVolume <= 0f && tune.isPlaying) tune.Stop();
            if (!heard) return;

            // The picture comes closer very slowly.
            float near = 1f + 0.05f * Mathf.SmoothStep(0f, 1f, (Time.unscaledTime - shownAt) / 40f);
            art.style.scale = new Scale(new Vector2(near, near));
            if (!open || Keyboard.current == null || !Keyboard.current.escapeKey.wasPressedThisFrame || Time.unscaledTime == shownAt) return;
            if (panel.childCount > 0) panel.Clear();
            else if (played && !game.IsOver) Close();
        }

        private void Click()
        {
            AudioClip clip = game.Sound.ClipOf(Cue.Click, out float volume);
            if (clip != null) clicks.PlayOneShot(clip, volume);
        }

        private AudioSource Voice(bool loop)
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = loop;
            source.spatialBlend = 0f;
            source.ignoreListenerPause = true;
            return source;
        }

        private static VisualElement Box(string classes)
        {
            var box = new VisualElement();
            foreach (string name in classes.Split(' ')) box.AddToClassList(name);
            return box;
        }

        private static Label Text(string name, string text)
        {
            var label = new Label(text) { pickingMode = PickingMode.Ignore };
            label.AddToClassList(name);
            return label;
        }

        private static VisualElement Picture(string name, Texture2D texture)
        {
            VisualElement box = Box(name);
            box.pickingMode = PickingMode.Ignore;
            box.style.backgroundImage = texture;
            return box;
        }
    }
}
