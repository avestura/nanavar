# Contributing to Nanavar

Open `dirs.sln` on Windows or follow the [build instructions](README.md#build-and-test). The WPF app lives in `desktop/Nanavar`, the host services in `desktop/Nanavar.Core`, and the FastDownload engine and original CLI in `src`.

- Describe the intended behavior and add a regression test for engine or queue changes. Use loopback servers and disposable local files for examples.
- Add both translations to `desktop/Nanavar/Strings.txt`. Check the affected screen in light English and dark Persian.
- Keep the relevant [workstream](docs/README.md) current. Record architecture decisions in a new numbered ADR.
- Use a Conventional Commits subject. Keep credentials, signed URLs, local folder names, library data, logs and machine-specific files out of patches, screenshots and issues.
- Run the desktop tests and the affected upstream tests before submitting.

The MIT license covers this fork. Preserve Microsoft's notices in the imported sources.
