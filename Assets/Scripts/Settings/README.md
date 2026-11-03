# CQC Settings

Define a settings class with public fields and mark it with `[SettingsDefinition(version)]`:

```csharp
using CQC.Settings;

[SettingsDefinition(1)]
public sealed class GameSettings
{
    public float MasterVolume = 1f;
    public bool Fullscreen = true;
}
```

The Editor window is available at `CQC/Windows/Settings Editor`. It discovers settings classes automatically and edits `Assets/Settings/DefaultSettings.XML`, `DefaultSettings.Windows.XML`, or `DefaultSettings.SteamDeck.XML`.

At runtime, construct `SettingsService<GameSettings>`, call `LoadAsync()` without awaiting it if startup should continue, and use `Get` or `GetSettings`. Reads return the caller's default (and warn) until loading completes. Runtime changes are written only by calling `SaveToDiskAsync()` or `SaveToDisk()`.

While the Editor window is open, changing a field immediately applies the in-memory value to all live `SettingsService<T>` instances of that type. This does not write XML; use `Save Default XML` when the change should become a default.

`ISettingsStorage` is the platform boundary. `PersistentDataSettingsStorage` is the default and writes to `Application.persistentDataPath`; platforms can provide another implementation.

When the `[SettingsDefinition]` version increases, fields missing from older XML are filled from the current C# defaults automatically. Existing values are preserved.
