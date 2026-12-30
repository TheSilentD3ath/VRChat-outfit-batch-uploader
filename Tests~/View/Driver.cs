// ============================================================
//  Runs the view without Unity
//
//  Reads one command per line (JSON) and answers with one line:
//  what is in the window now, and what was asked of the host.
//  view.js is the other side. "--style" checks the style sheet.
//  Everything is started by tools/view-check.py.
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

        private static SampleHost _host;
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
                    var c = JsonDocument.Parse(line).RootElement;
                    bool told = Do(c, thread);
                    answer = new { html = _host.Panel.Html(), told, log = _host.Log.ToArray(), focus = Name(_host.Panel.Focus.focusedElement),
                        planned = Panel.Scheduled.Count(i => i.Of.panel != null) };
                    _host.Log.Clear();
                }
                catch (Exception ex) { answer = new { error = ex.ToString() }; }
                Console.WriteLine(JsonSerializer.Serialize(answer));
            }
            return 0;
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

        private static bool Do(JsonElement c, OneThread thread)
        {
            string Text(string key, string or = "") => c.TryGetProperty(key, out var v) ? v.GetString() : or;
            bool Is(string key) => c.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.True;
            switch (Text("do"))
            {
                case "start":
                    Panel.Scheduled.Clear();
                    _host = Scenes.Make(Text("scene"));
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
                    return false;
                case "boxes":
                    var boxes = new Dictionary<int, float[]>();
                    foreach (var b in c.GetProperty("boxes").EnumerateObject()) boxes[int.Parse(b.Name)] = b.Value.EnumerateArray().Select(v => v.GetSingle()).ToArray();
                    return _host.Panel.Boxes(boxes);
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
            long until = Clock.ElapsedMilliseconds + (c.TryGetProperty("ms", out var ms) ? ms.GetInt64() : 0);
            do
            {
                while (thread.Work.TryTake(out var work, (int)Math.Max(0, Math.Min(10, until - Clock.ElapsedMilliseconds)))) work();
                _host.Panel.RunScheduled(Clock.ElapsedMilliseconds);
            } while (Clock.ElapsedMilliseconds < until);
            return false;
        }
    }
}
