# Contributing

Fixes and improvements are welcome. Open an issue to describe the problem or proposed change, or submit a pull request.

- Keep game integration, UI, backups, updates and diagnostics independent. A UI fault should not stop a running server.
- Use isolated test profiles. Never include real worlds, player details, credentials, personal paths, game downloads or commercial assets.
- Check that existing profiles and saves remain usable after the change.
- Explain how you tested the change. A successful build or mock test is different from installing the app and joining a real server.

The project uses the MIT license. See [LICENSE](LICENSE).
