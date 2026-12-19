# Rust Command Browser

An Oxide/uMod Rust plugin that automatically lists registered plugin chat and console commands in an in-game GUI.

**Note:** This project was made with AI assistance. Review and test it on your server before use.

## Installation

1. Copy `CommandBrowser.cs` to your server's `oxide/plugins` directory.
2. Reload the plugin with `oxide.reload CommandBrowser`.
3. Give the relevant groups the permissions below.

## Usage

- `/commands` — open the command browser.
- Use the **Previous** and **Next** buttons to navigate pages.
- `/commands <text>` — search command names and plugin names.

The browser reads Oxide's registered plugin command lists when it opens. It lists plugin commands registered with Oxide; it does not list every built-in Rust command.

## Permissions

- `commandbrowser.use` — allows players to open the browser and view chat commands.
- `commandbrowser.console` — additionally shows plugin console commands.
- Server admins bypass both permissions.

Examples:

```text
oxide.grant group default commandbrowser.use
oxide.grant group admin commandbrowser.console
```

