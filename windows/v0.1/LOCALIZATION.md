# Languages

CoopHarbor includes offline interface catalogs for Russian, English, Simplified Chinese, Spanish, Hindi, Arabic, French, Portuguese, Japanese and German. The Windows installer prompts for a language before showing the installation screen. The default comes from the current Windows UI language (English for unsupported languages). Settings lets users change the choice; it applies the next time CoopHarbor starts.

The user-owned `language-v01.txt` stores only an allowlisted locale identifier. Repair and removal preserve the existing choice, and upgrades suggest the previous installation's language. Arabic forms are mirrored; paths, passwords, IP addresses, native commands and config keys retain their original values. No translation service or network connection is required.

Catalogs in `src/locales/*.tsv` are embedded during app and installer compilation. Each UTF-8 line has exactly 10 columns in this order:

```
Russian<TAB>English<TAB>Chinese<TAB>Spanish<TAB>Hindi<TAB>Arabic<TAB>French<TAB>Portuguese<TAB>Japanese<TAB>German
```

Entries use exact source text. Encode line breaks as literal `\n` or `\r`; do not include tabs inside values. Keep format placeholders (such as `{0}`) unchanged. A missing translation falls back to original Russian text; invalid rows are ignored and detected by the localization smoke test.

The initial catalogs cover the installer, main view, creation wizard, common actions, settings, contextual help, and many per-game UI labels. Some advanced game-specific setting descriptions, runtime errors and native game logs remain untranslated. The installer uses neutral Russian screenshots to show the actual layout; labels around them tell the user that these are Russian previews.

Test with `build.ps1 -Test -UISmoke`; this includes the locale chooser, language preferences, actual Windows forms for all ten languages, Arabic layout, and tests that the world configuration and clipboard password remain unchanged. The installer fixture checks localized forms, selection values and repair/uninstall behavior. These are isolated UI tests, not game server launch tests or independent native-speaker review.
