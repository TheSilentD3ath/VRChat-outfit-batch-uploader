// ============================================================
//  Checks a style sheet the way Unity's importer does
//
//  Uses the parser and the validator from the installed editor
//  (by reflection, nothing of Unity runs besides them). Unity only
//  shows such mistakes as warnings on import and ignores the line.
// ============================================================
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;

namespace ShiroTools.Preview
{
    internal static class StyleCheck
    {
        const BindingFlags All = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

        /// <param name="managed">The folder Editor/Data/Managed of the installed editor.</param>
        public static int Run(string managed, string file)
        {
            AppDomain.CurrentDomain.AssemblyResolve += (_, e) =>
            {
                string name = new AssemblyName(e.Name).Name + ".dll";
                foreach (string folder in new[] { managed, Path.Combine(managed, "UnityEngine") })
                    if (File.Exists(Path.Combine(folder, name))) return Assembly.LoadFrom(Path.Combine(folder, name));
                return null;
            };
            var ui = Assembly.LoadFrom(Path.Combine(managed, "UnityEngine", "UnityEngine.UIElementsModule.dll"));
            var css = Assembly.LoadFrom(Path.Combine(managed, "ExCSS.Unity.dll"));

            var validatorType = ui.GetType("UnityEngine.UIElements.StyleSheets.StyleValidator", true);
            object validator = Activator.CreateInstance(validatorType, true);
            var validate = validatorType.GetMethod("ValidateProperty", All);
            var parseSelector = ui.GetType("UnityEngine.UIElements.StyleSheets.CSSSpec", true).GetMethod("ParseSelector", All);

            object parser = Activator.CreateInstance(css.GetType("ExCSS.Parser", true));
            object sheet = parser.GetType().GetMethod("Parse", new[] { typeof(string) }).Invoke(parser, new object[] { File.ReadAllText(file) });

            int problems = 0, properties = 0, selectors = 0, rules = 0;
            void Say(string text) { problems++; Console.WriteLine(text); }

            foreach (object error in (IEnumerable)Get(sheet, "Errors")) Say($"line {Get(error, "Line")}: syntax: {Get(error, "Message")}");

            var pseudo = new HashSet<string>();
            foreach (object rule in (IEnumerable)Get(sheet, "StyleRules"))
            {
                rules++;
                foreach (string selector in Simple(Get(rule, "Selector")))
                {
                    selectors++;
                    var call = new object[] { selector, null };
                    if (!(bool)parseSelector.Invoke(null, call)) { Say($"line {Get(rule, "Line")}: selector '{selector}'"); continue; }
                    foreach (object part in (Array)call[1])
                    {
                        string type = Get(part, "type").ToString();
                        if (type == "Unknown" || type == "RecursivePseudoClass") Say($"line {Get(rule, "Line")}: selector '{selector}' ({type})");
                        if (type == "PseudoClass") pseudo.Add((string)Get(part, "value"));
                    }
                }
                foreach (object property in (IEnumerable)Get(rule, "Declarations"))
                {
                    properties++;
                    string name = (string)Get(property, "Name"), value = Get(property, "Term").ToString();
                    object result = validate.Invoke(validator, new object[] { name, value });
                    if (!(bool)Get(result, "success")) Say($"line {Get(property, "Line")}: {name}: {value} — {Get(result, "message")} {Get(result, "hint")}");
                }
            }
            Console.WriteLine($"{Path.GetFileName(file)}: {rules} rules, {selectors} selectors, {properties} properties, {problems} problem(s). Pseudo classes: {string.Join(", ", pseudo.OrderBy(p => p))}");
            return problems == 0 ? 0 : 1;
        }

        // SimpleSelector, ComplexSelector (parts with combinators) and AggregateSelectorList (a, b) of ExCSS.
        static IEnumerable<string> Simple(object selector)
        {
            string type = selector.GetType().Name;
            if (type == "ComplexSelector") { foreach (object part in (IEnumerable)selector) foreach (string s in Simple(Get(part, "Selector"))) yield return s; }
            else if (type == "AggregateSelectorList" && (string)Get(selector, "Delimiter") != "") { foreach (object part in (IEnumerable)selector) foreach (string s in Simple(part)) yield return s; }
            else yield return selector.ToString();
        }

        static object Get(object o, string name)
        {
            for (var t = o.GetType(); t != null; t = t.BaseType)
            {
                var p = t.GetProperty(name, All | BindingFlags.DeclaredOnly); if (p != null) return p.GetValue(o);
                var f = t.GetField(name, All | BindingFlags.DeclaredOnly); if (f != null) return f.GetValue(o);
            }
            throw new MissingMemberException(o.GetType().FullName, name);
        }
    }
}
