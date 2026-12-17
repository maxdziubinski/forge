# Contributing to Forge

Use [GitHub Issues](https://github.com/maxdziubinski/forge/issues) for reproducible bugs or proposals. Check existing reports first. Use [private reporting](SECURITY.md) for anything sensitive. Please keep discussions constructive and focused on behaviour.

1. Read the [build guide](docs/Building.md) and reproduce the current behaviour. For a new tool read [the development guide](TOOL_DEVELOPMENT.md).
2. Keep changes focused. Preserve standalone boundaries, keyboard access, high contrast, Australian English and offline operation. Explain any new dependency, its licence and its size.
3. Add a regression test with synthetic inputs. Run a locked restore and both test projects. For interface changes, check relevant styles and include application-only screenshots.
4. Explain what changed, how to reproduce it, what passed and what remains untested. Include no keys, logs, personal settings, ZIPs, private paths or compiled outputs.

Only submit work you have permission to share under the [MIT License](LICENSE).
