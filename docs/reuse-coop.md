# Install the package

Other projects use Core as the Unity package `com.thekingsdom.core`. The package is in `Packages/com.thekingsdom.core`. It contains the Core assemblies and the sample "Game Starter". The tests stay in this repository.

## Requirements

- Unity `6000.7.0b7` or later.
- Photon Fusion 2. The version in this repository is `2.1.3`. Fusion is mandatory. Without it, the package does not compile.
- UniTask `2.5.11`.

A package cannot declare Fusion or a Git package as a dependency. You must add them to the target project.

Package Manager installs the other dependencies: Addressables, Input System, Mono Cecil, uGUI with TextMeshPro, and the IMGUI and UI Elements modules.

## Install

1. Import the Photon Fusion 2 SDK into the target project.
2. Add UniTask to `Packages/manifest.json`:

   ```json
   "com.cysharp.unitask": "https://github.com/Cysharp/UniTask.git?path=src/UniTask/Assets/Plugins/UniTask#2.5.11"
   ```

3. Add the package to the same file:

   ```json
   "com.thekingsdom.core": "https://github.com/TheKingsdom/core.git?path=/Packages/com.thekingsdom.core"
   ```

4. In the Fusion network project config, add `Core.Networking.Fusion` and `Core.Networking.Players` to the assemblies to weave.
5. Enable the Input System for the player.

To lock a version, add `#` and a tag or a commit hash to the end of the package URL. To develop the package and a project at the same time, use a local path: `"file:C:/path/to/core/Packages/com.thekingsdom.core"`.

## Import the sample

1. Open the Package Manager and select **Core**.
2. Open the **Samples** tab.
3. Import **Game Starter**.

Unity copies the sample into `Assets/Samples`. The sample contains the `Game` and `Game.Editor` assemblies, `ClientScene` and `RecordsStorage` in a `Resources` folder. The copy is your game code, so you can change it. A package update does not change the copy.

If the project already has a `Resources/RecordsStorage` asset, keep only one of the two assets. The camera in `ClientScene` has Universal Render Pipeline data. In a project without this pipeline, remove the missing script from the camera.

Without the sample, make your own subclass of `Client` and a `RecordsStorage` asset. Create the asset with `Assets > Create > Create RecordStorage` and put it in a `Resources` folder.

## Assemblies

| Assembly | Project dependencies | Package dependencies |
|----------|----------------------|----------------------|
| `Core` | None | UniTask, Addressables |
| `Core.Lifetime` | None | None |
| `Core.Networking.Core` | None | None |
| `Core.Networking.Fusion` | Core, Network policies | Fusion, Photon Realtime, UniTask |
| `Core.Networking.Players` | Core, Fusion, Network policies | Fusion, UniTask |
| `Core.Input` | Core | Input System |
| `Core.UI` | Core, Input, Lifetime | uGUI, TextMeshPro, Input System, UniTask |
| `Game` (sample) | Core and the coop assemblies | Fusion, uGUI, TextMeshPro, Input System, UniTask |

## Configure the game

These steps use the sample.

1. Add a bootstrap scene with `Game.Bootstrap.GameClient` and a session scene to the enabled build scenes.
2. Add a scene `NetworkObject` and `PlayerSessionDirector` to the session scene. Set the Master Client Object flag.
3. Assign a baked prefab with `NetworkObject` and `PlayerAvatar` to the director. Use the Master Client Object flag for an avatar that the authority must keep on a peer departure. Rebuild the Fusion prefab table.
4. Create the assets with `Assets > Create > Core > Coop > Session Settings` and `Windows Settings`. Add both assets to `Resources/RecordsStorage`.
5. Set the scene asset path and game view asset ID in `SessionRecord`. Set the loading window asset ID and the optional pause window asset ID in `WindowsRecord`. With the default asset service each ID is a Resources path without a file extension.
6. Add a canvas and a raycaster to each interactive window prefab. Assign the cancel button in `LoadingWindow`. A pause prefab can call `Cancel`, `Leave`, and `Disconnect` on `PauseWindow`.
7. Set the Fusion App ID in `PhotonAppSettings` for online rooms. Single sessions run locally.

## Start and stop a session

Use `ISessionModule` to create, join, or reconnect. Use the `OperationResult` to show errors. Call `LeaveAsync` when the player exits the room.

Set a startup room and optional region in `SessionRecord` to join at `IGameStarted`. Enable resume on startup to use a saved locator when there is no startup room. Leave the session scene path empty for the default client startup.

Derive the game view from `GameSessionView` and read `Data` in `ManagedStart`. The module supplies the loaded scene, the ready local avatar, and the current connection snapshot. Use `ISessionModuleInternal` for view commands and the module broadcaster for later snapshots. Unsubscribe in `ManagedDispose`.

## Release a new version

1. Run `Tools/sync-sample.ps1 -Check`. If the check fails, run the script without `-Check`.
2. Change `version` in `package.json` and add an entry to `CHANGELOG.md`.
3. Commit the changes. Then add a Git tag with the version number, for example `v0.1.0`.

Read [Coop sessions](architecture/coop-sessions.md), [Game/Windows](architecture/game/windows.md), and [Testing](testing.md).
