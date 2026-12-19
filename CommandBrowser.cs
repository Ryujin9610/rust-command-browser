using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Oxide.Core;
using Oxide.Game.Rust.Libraries;
using Oxide.Core.Plugins;
using Oxide.Game.Rust.Cui;
using UnityEngine;

namespace Oxide.Plugins
{
    [Info("CommandBrowser", "OpenAI", "1.2.2")]
    [Description("Browses registered plugin commands in a permission-controlled GUI.")]
    public class CommandBrowser : RustPlugin
    {
        private const string UsePermission = "commandbrowser.use";
        private const string ConsolePermission = "commandbrowser.console";
        private const string UiName = "CommandBrowser.UI";
        private const int PageSize = 8;
        private readonly HashSet<ulong> openUi = new HashSet<ulong>();

        private class CommandEntry
        {
            public string Plugin;
            public string Command;
            public bool IsConsole;
        }

        private void Init()
        {
            permission.RegisterPermission(UsePermission, this);
            permission.RegisterPermission(ConsolePermission, this);
        }

        [ChatCommand("commands")]
        private void Commands(BasePlayer player, string command, string[] args)
        {
            if (player == null) return;
            if (!HasPermission(player, UsePermission))
            {
                SendReply(player, "You do not have permission to use the command browser.");
                return;
            }

            int page = 0;
            string search = string.Empty;
            if (args != null && args.Length > 0)
            {
                int parsed;
                if (int.TryParse(args[0], out parsed)) page = Math.Max(0, parsed - 1);
                else search = string.Join(" ", args);
            }
            ShowBrowser(player, page, search);
        }

        private bool HasPermission(BasePlayer player, string perm)
        {
            return player.IsAdmin || permission.UserHasPermission(player.UserIDString, perm);
        }

        private void ShowBrowser(BasePlayer player, int page, string search)
        {
            bool canSeeConsole = HasPermission(player, ConsolePermission);
            List<CommandEntry> all = DiscoverCommands(canSeeConsole);
            List<CommandEntry> entries = all.Where(e => string.IsNullOrEmpty(search) ||
                e.Plugin.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0 ||
                e.Command.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0)
                .OrderBy(e => e.Plugin, StringComparer.OrdinalIgnoreCase)
                .ThenBy(e => e.Command, StringComparer.OrdinalIgnoreCase)
                .ToList();

            int pages = Math.Max(1, (entries.Count + PageSize - 1) / PageSize);
            page = Math.Max(0, Math.Min(page, pages - 1));
            string pageUi = UiName + ".Page";

            // Keep the cursor-enabled root alive while paging. Recreating that root makes
            // Rust recenter the mouse; only replace the child content below.
            if (!openUi.Contains(player.userID))
            {
                var root = new CuiElementContainer();
                root.Add(new CuiPanel
                {
                    Image = { Color = "0.07 0.09 0.12 0.97" },
                    RectTransform = { AnchorMin = "0.23 0.14", AnchorMax = "0.77 0.86" },
                    CursorEnabled = true
                }, "Overlay", UiName);
                CuiHelper.AddUi(player, root);
                openUi.Add(player.userID);
            }

            CuiHelper.DestroyUi(player, pageUi);
            var ui = new CuiElementContainer();
            ui.Add(new CuiPanel
            {
                Image = { Color = "0 0 0 0" },
                RectTransform = { AnchorMin = "0 0", AnchorMax = "1 1" }
            }, UiName, pageUi);

            AddLabel(ui, pageUi, "COMMAND BROWSER", "0.04 0.90", "0.70 0.98", 22, "1 0.78 0.32 1", TextAnchor.MiddleLeft);
            AddLabel(ui, pageUi, $"Page {page + 1}/{pages}  •  {entries.Count} commands" + (string.IsNullOrEmpty(search) ? "" : $"  •  Search: {search}"),
                "0.04 0.84", "0.96 0.90", 13, "0.78 0.82 0.87 1", TextAnchor.MiddleLeft);

            if (entries.Count == 0)
                AddLabel(ui, pageUi, "No registered plugin commands found.", "0.05 0.55", "0.95 0.72", 18, "1 1 1 1", TextAnchor.MiddleCenter);

            int row = 0;
            foreach (CommandEntry entry in entries.Skip(page * PageSize).Take(PageSize))
            {
                float top = 0.81f - row * 0.082f;
                float bottom = top - 0.075f;
                string category = entry.IsConsole ? "CONSOLE" : "CHAT";
                string commandText = entry.IsConsole ? entry.Command : "/" + entry.Command;
                string color = entry.IsConsole ? "1 0.62 0.43 1" : "0.56 0.80 1 1";
                AddLabel(ui, pageUi, entry.Plugin, $"0.05 {bottom}", $"0.34 {top}", 13, "0.89 0.91 0.94 1", TextAnchor.MiddleLeft);
                AddLabel(ui, pageUi, category, $"0.36 {bottom}", $"0.53 {top}", 11, color, TextAnchor.MiddleCenter);
                AddLabel(ui, pageUi, commandText, $"0.54 {bottom}", $"0.95 {top}", 13, color, TextAnchor.MiddleLeft);
                row++;
            }

            string searchArg = (search ?? string.Empty).Replace("\\", "\\\\").Replace("\"", "\\\"");
            AddButton(ui, pageUi, "‹ PREVIOUS", "commandbrowser.page " + Math.Max(0, page - 1) + " " + searchArg,
                "0.04 0.035", "0.25 0.105", page > 0 ? "0.20 0.25 0.31 1" : "0.12 0.14 0.17 1");
            AddButton(ui, pageUi, "SEARCH IN CHAT", "commandbrowser.hint",
                "0.275 0.035", "0.52 0.105", "0.20 0.25 0.31 1");
            AddButton(ui, pageUi, "NEXT ›", "commandbrowser.page " + Math.Min(pages - 1, page + 1) + " " + searchArg,
                "0.545 0.035", "0.75 0.105", page < pages - 1 ? "0.20 0.25 0.31 1" : "0.12 0.14 0.17 1");
            AddButton(ui, pageUi, "CLOSE", "commandbrowser.close",
                "0.775 0.035", "0.96 0.105", "0.45 0.18 0.16 1");

            CuiHelper.AddUi(player, ui);
            if (!string.IsNullOrEmpty(search))
                SendReply(player, "To search, use /commands <text>. Example: /commands teleport");
        }

        private void AddLabel(CuiElementContainer ui, string parent, string text, string min, string max, int size, string color, TextAnchor align)
        {
            ui.Add(new CuiLabel
            {
                Text = { Text = text, FontSize = size, Color = color, Align = align, Font = "robotocondensed-bold.ttf" },
                RectTransform = { AnchorMin = min, AnchorMax = max }
            }, parent);
        }

        private void AddButton(CuiElementContainer ui, string parent, string text, string command, string min, string max, string color)
        {
            ui.Add(new CuiButton
            {
                Button = { Color = color, Command = command, Close = string.Empty },
                Text = { Text = text, FontSize = 12, Color = "1 1 1 1", Align = TextAnchor.MiddleCenter, Font = "robotocondensed-bold.ttf" },
                RectTransform = { AnchorMin = min, AnchorMax = max }
            }, parent);
        }

        [ConsoleCommand("commandbrowser.page")]
        private void PageCommand(ConsoleSystem.Arg arg)
        {
            BasePlayer player = arg.Player();
            if (player == null || !HasPermission(player, UsePermission)) return;
            int page = 0;
            if (arg.Args != null && arg.Args.Length > 0)
            {
                string pageText = arg.Args[0] == null ? string.Empty : arg.Args[0].ToString();
                if (!int.TryParse(pageText, out page)) page = 0;
            }
            string search = arg.Args != null && arg.Args.Length > 1
                ? string.Join(" ", arg.Args.Skip(1).Select(value => value == null ? string.Empty : value.ToString()))
                : string.Empty;
            ShowBrowser(player, page, search);
        }

        [ConsoleCommand("commandbrowser.close")]
        private void CloseCommand(ConsoleSystem.Arg arg)
        {
            BasePlayer player = arg.Player();
            if (player == null) return;
            CuiHelper.DestroyUi(player, UiName);
            openUi.Remove(player.userID);
        }

        [ConsoleCommand("commandbrowser.hint")]
        private void SearchHint(ConsoleSystem.Arg arg)
        {
            BasePlayer player = arg.Player();
            if (player != null) SendReply(player, "Search from chat with /commands <text>, for example /commands teleport.");
        }

        private List<CommandEntry> DiscoverCommands(bool includeConsole)
        {
            var found = new Dictionary<string, CommandEntry>(StringComparer.OrdinalIgnoreCase);
            try
            {
                Command library = Interface.Oxide.GetLibrary<Command>();
                AddRegistry(found, library, "chatCommands", false);
                if (includeConsole) AddRegistry(found, library, "consoleCommands", true);
            }
            catch (Exception ex)
            {
                PrintError("Command discovery failed: " + ex);
            }
            return found.Values.ToList();
        }

        private void AddRegistry(Dictionary<string, CommandEntry> found, object library, string registryName, bool isConsole)
        {
            if (library == null) return;
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            object registry = null;
            for (Type type = library.GetType(); type != null && registry == null; type = type.BaseType)
            {
                FieldInfo field = type.GetField(registryName, flags);
                if (field != null) registry = field.GetValue(library);
                if (registry == null)
                {
                    PropertyInfo property = type.GetProperty(registryName, flags);
                    if (property != null) registry = property.GetValue(library, null);
                }
            }

            IDictionary dictionary = registry as IDictionary;
            if (dictionary == null) return;
            foreach (DictionaryEntry item in dictionary)
            {
                string commandName = Convert.ToString(item.Key);
                string owner = GetPluginName(item.Value);
                if (string.IsNullOrEmpty(commandName) || string.IsNullOrEmpty(owner) ||
                    owner.Equals(Name, StringComparison.OrdinalIgnoreCase)) continue;
                string key = (isConsole ? "console|" : "chat|") + owner + "|" + commandName;
                found[key] = new CommandEntry { Plugin = owner, Command = commandName, IsConsole = isConsole };
            }
        }

        private string GetPluginName(object registration)
        {
            if (registration == null) return null;
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            object current = registration;
            for (int depth = 0; depth < 4 && current != null; depth++)
            {
                Plugin directPlugin = current as Plugin;
                if (directPlugin != null) return string.IsNullOrEmpty(directPlugin.Title) ? directPlugin.Name : directPlugin.Title;

                Type type = current.GetType();
                object next = ReadMember(type, current, "Plugin", flags);
                if (next == null) next = ReadMember(type, current, "Callback", flags);
                if (next == null) next = ReadMember(type, current, "Source", flags);
                if (next == current) break;
                current = next;
            }
            return null;
        }

        private object ReadMember(Type type, object target, string name, BindingFlags flags)
        {
            PropertyInfo property = type.GetProperty(name, flags);
            if (property != null && property.GetIndexParameters().Length == 0)
            {
                try { return property.GetValue(target, null); } catch { }
            }
            FieldInfo field = type.GetField(name, flags);
            if (field != null)
            {
                try { return field.GetValue(target); } catch { }
            }
            return null;
        }

        private void Unload()
        {
            foreach (BasePlayer player in BasePlayer.activePlayerList)
            {
                CuiHelper.DestroyUi(player, UiName);
            }
            openUi.Clear();
        }

        private void OnPlayerDisconnected(BasePlayer player, string reason)
        {
            if (player != null) openUi.Remove(player.userID);
        }
    }
}