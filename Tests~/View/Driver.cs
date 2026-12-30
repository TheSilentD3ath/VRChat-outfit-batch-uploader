// ============================================================
//  Runs the view without Unity
//
//  Reads one command per line (JSON). Whenever the view has to be
//  drawn meanwhile, it writes what is in the window now and reads
//  where everything is. The last line says that the command is done
//  and what was asked of the host. view.js is the other side.
//  "--style" checks the style sheet. Everything is started by
//  tools/view-check.py.
// ============================================================
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text.Json;
using System.Threading;
using UnityEngine;
using UnityEngine.UIElements;

namespace ShiroTools.Preview
{
    internal static class Program
    {
        private sealed class OneThread : SynchronizationContext
        {
            public readonly BlockingCollection<Action> Work = new BlockingCollection<Action>();
            public override void Post(SendOrPostCallback call, object state) => Work.Add(() => call(state));
        }

        private const int PASSES = 9;   // Unity gives up after ten and reports an error

        private static SampleHost _host;
        private static string _drawn;    // what the browser shows
        private static int _passes;
        private static readonly Stopwatch Clock = Stopwatch.StartNew();

        private static int Main(string[] args)
        {
            if (args.Length == 3 && args[0] == "--style") return StyleCheck.Run(args[1], args[2]);
            var thread = new OneThread();
            SynchronizationContext.SetSynchronizationContext(thread);
            string line;
            while ((line = Console.ReadLine()) != null)
            {
                object answer;
                try
                {
                    _passes = 0;
                    Do(JsonDocument.Parse(line).RootElement, thread);
                    answer = new { log = _host.Log.ToArray(), focus = Name(_host.Panel.Focus.focusedElement), passes = _passes,
                        planned = Panel.Scheduled.Count(i => i.Of.panel != null) };   // what the view wants to do later by itself
                    _host.Log.Clear();
                }
                catch (Exception ex) { answer = new { error = ex.ToString() }; }
                Console.WriteLine(JsonSerializer.Serialize(answer));
            }
            return 0;
        }

        /// <summary>Has the view drawn and tells it where everything is, until nothing changes any more.</summary>
        private static void LayOut()
        {
            for (int pass = 1; ; pass++)
            {
                string html = _host.Panel.Html();
                if (html == _drawn) return;
                if (pass > PASSES) throw new InvalidOperationException("The layout does not settle.");
                _passes = Math.Max(_passes, pass);
                _drawn = html;
                Console.WriteLine(JsonSerializer.Serialize(new { draw = html }));
                _host.Panel.Boxes(JsonSerializer.Deserialize<Dictionary<int, float[]>>(Console.ReadLine()));
            }
        }

        private static string Name(VisualElement e)
        {
            for (; e != null; e = e.parent)
            {
                if (!string.IsNullOrEmpty(e.name)) return e.name;
                if (e is OutfitTile tile) return "tile " + tile.Key;
                if (e is StudioView) return "(view)";
            }
            return "";
        }

        private static void Do(JsonElement c, OneThread thread)
        {
            string Text(string key, string or = "") => c.TryGetProperty(key, out var v) ? v.GetString() : or;
            bool Is(string key) => c.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.True;
            switch (Text("do"))
            {
                case "start":
                    Panel.Scheduled.Clear();
                    _drawn = null;
                    _host = Scenes.Make(Text("scene"));
                    _host.Panel.LayOutNow = LayOut;
                    _host.T = Text("lang") == "de" ? Texts.German : Texts.English;
                    _host.Dark = !Is("light");
                    _host.Still = Is("still");
                    if (Text("page") != "") _host.Ui.page = Enum.Parse<StudioPage>(Text("page"));
                    if (Text("tab") != "") _host.Ui.tab = Enum.Parse<StudioTab>(Text("tab"));
                    if (Text("selected") != "") _host.Ui.selected = Text("selected");
                    if (Text("platform") != "") _host.Platform = Enum.Parse<UploadPlatform>(Text("platform"));
                    if (Text("ending") != "") _host.Ui.ending = Enum.Parse<SimulatedEnding>(Text("ending"));
                    if (Text("search") != "") _host.Ui.search = Text("search");
                    _host.Ui.asList = Is("list");
                    _host.Ui.queueOpen = Is("queue");
                    _host.Ui.reviewing = Is("review");
                    _host.Ui.detailOpen = Is("detail");
                    _host.Ui.adding = Is("adding");
                    if (c.TryGetProperty("speed", out var speed)) _host.Speed = speed.GetInt32();
                    _host.Build();
                    break;
                case "resized": _drawn = null; break;
                case "click": _host.Panel.Click(_host.Panel.Find(c.GetProperty("id").GetInt32())); break;
                case "key":
                    string key = Text("key");
                    bool one = key.Length == 1;
                    _host.Panel.Key(one ? (key == " " ? KeyCode.Space : KeyCode.Other) : Enum.Parse<KeyCode>(key), one ? key[0] : key == "Return" ? '\n' : key == "Space" ? ' ' : '\0', Is("shift"));
                    break;
                case "wheel": _host.Panel.Wheel(_host.Panel.Find(c.GetProperty("id").GetInt32()), c.GetProperty("lines").GetSingle()); break;
                case "menu": _host.Menu.First(m => m.Text == Text("choose")).Action(); break;
                case "edit": _host.Checks.MarkEdited(); _host.Refresh(); break;   // as if something was changed in the scene
                case "question": _host.QuestionInPanel = Is("on"); _host.Refresh(); break;
                case "notice": _host.Notice = Text("text"); _host.NoticeTone = Enum.Parse<Tone>(Text("tone", "Neutral")); _host.Refresh(); break;
                case "rebuild": _host.Build(); break;   // like a script reload: a new view with the saved StudioUi
                case "wait": break;
                default: throw new ArgumentException(c.ToString());
            }
            long wait = c.TryGetProperty("ms", out var ms) ? ms.GetInt64() : 0, until = Clock.ElapsedMilliseconds + wait;
            for (int tick = 1; ; tick++)
            {
                while (thread.Work.TryTake(out var work, (int)Math.Max(0, Math.Min(10, until - Clock.ElapsedMilliseconds)))) work();
                _host.Panel.RunScheduled(Clock.ElapsedMilliseconds);
                LayOut();   // Unity draws after every tick, and only then
                // Whoever waits at all waits until everything has settled, also on a slow computer.
                if (Clock.ElapsedMilliseconds >= until && (wait == 0 || tick > 9 || !_host.Panel.SomethingIsDue(Clock.ElapsedMilliseconds))) return;
            }
        }
    }
}
