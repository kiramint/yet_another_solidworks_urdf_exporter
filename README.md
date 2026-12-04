# Yet Another SolidWorks to URDF Exporter

Fork from upstream: [ros/solidworks_urdf_exporter](https://github.com/ros/solidworks_urdf_exporter/releases):

This software is developed for SolidWorks 2026 only. It targets .NET Framework 4.8. For SolidWorks 2021 and earlier, use the upstream releases above. The upstream add-in listed SolidWorks 2018 SP5 as its minimum; see [issue 73](https://github.com/ros/solidworks_urdf_exporter/issues/73).

## Usage

See the [ROS Wiki](http://wiki.ros.org/sw_urdf_exporter) and the [tutorials](http://wiki.ros.org/sw_urdf_exporter/Tutorials).

## Build a release locally

Build the installer on a machine that has SolidWorks installed, then upload it to a GitHub Release by hand.

The project references four interop assemblies from the local SolidWorks directory. They are not stored in the repository:

- `SolidWorks.Interop.sldworks.dll`
- `SolidWorks.Interop.swconst.dll`
- `SolidWorks.Interop.swpublished.dll`
- `solidworkstools.dll`

They sit next to `sldworks.exe`. The `SolidWorksDir` property defaults to `C:\Program Files\SOLIDWORKS Corp\SOLIDWORKS`. When SolidWorks is installed somewhere else, pass `/p:SolidWorksDir` pointing at that directory.

### Prerequisites

- Visual Studio 2022 with the ".NET desktop development" workload and the .NET Framework 4.8 targeting pack
- NuGet. The `packages/` directory is gitignored, so restore it after a fresh clone
- [Inno Setup 6](https://jrsoftware.org/isinfo.php) when you want the installer

Open the terminal as Administrator. The pre-build event runs `$(SolutionDir)scripts\UpdateVersionInfo.ps1`, so build the solution `SW2URDF.sln`.

```powershell
nuget restore SW2URDF.sln

& "C:\Program Files\Microsoft Visual Studio\2022\Community\MSBuild\Current\Bin\MSBuild.exe" `
  SW2URDF.sln /p:Configuration=Debug /p:Platform=x64 `
  "/p:SolidWorksDir=C:\Program Files\SOLIDWORKS Corp\SOLIDWORKS"
```

`INSTALL\Install.iss` packages `SW2URDF\bin\x64\Debug`, so a release build uses Debug|x64. The post-build event registers that DLL with `C:\Windows\Microsoft.NET\Framework64\v4.0.30319\RegAsm.exe /codebase`, which is why the terminal needs to be elevated. A successful registration prints `Types registered successfully`. The DLL is unsigned, so RegAsm also prints RA0000. Registration still completes.

To debug in Visual Studio, start it as Administrator, set the configuration to Debug and the platform to x64. On the Debug page of the `SW2URDF` project, set "Start external program" to the local `SLDWORKS.exe`.

Before each build, `scripts\UpdateVersionInfo.ps1` writes `git describe --tags --long --dirty --always` into `AssemblyInformationalVersion`. A dirty working tree puts `-dirty` in that string. Commit before you build the installer.

### Installer

Build Debug|x64 first. The Inno Setup script reads the file version from `SW2URDF\bin\x64\Debug\SW2URDF.dll` and fails when that file is missing.

```powershell
& "C:\Program Files (x86)\Inno Setup 6\ISCC.exe" INSTALL\Install.iss
```

`OutputDir` in the script is `..\..\INSTALL\OUTPUT` relative to `INSTALL\`. The setup file is written one directory above the repository: `..\INSTALL\OUTPUT\sw2urdfSetup.exe`.

The installer copies the files to `C:\Program Files\SolidWorks Corp\SolidWorks\URDFExporter` and runs RegAsm on that copy. Uninstall runs `RegAsm /unregister`.

### Publish the release

Tag the commit and attach the installer:

```powershell
git tag vX.Y.Z
git push origin vX.Y.Z
gh release create vX.Y.Z ..\INSTALL\OUTPUT\sw2urdfSetup.exe --title "vX.Y.Z" --notes-file notes.md
```

`origin` is the remote of the current clone. The tag name is yours to choose. The version embedded in the installer comes from the DLL and can differ from the tag.

## Convert 3DXML meshes to DAE

If the export wrote 3DXML meshes, scikit-robot can convert them to DAE and rewrite the URDF. Colored meshes then show up in RViz.

```bash
pip3 install scikit-robot -U
convert-urdf-mesh <URDF_PATH> --output <OUTPUT_URDF_PATH>
```

## Build errors

`AxImp.exe` is missing: confirm that the .NET desktop development workload is installed. If it still fails, install the Windows 10 SDK.

`Resources.resx` is empty: the file is `SW2URDF/Properties/Resources.resx`. Delete the empty file, right-click `SW2URDF` in Solution Explorer, open Properties, and recreate it from the Resources tab.

NuGet reports a missing `packages\xunit.core.2.4.1\build\xunit.core.props`: run `nuget restore SW2URDF.sln`.

The pre-build event path contains `*Undefined*scripts\UpdateVersionInfo.ps1`: the build targeted the csproj alone, so `SolutionDir` was empty. Build `SW2URDF.sln`.
