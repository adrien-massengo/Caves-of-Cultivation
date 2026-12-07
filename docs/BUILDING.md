# Building and checking

Everything a player needs is already in `mods/`. This page is for people who want to check the files, build the
install ZIPs, or rebuild the shader bundle.

## Requirements

| Tool | Version | Needed for |
|---|---|---|
| Caves of Qud | 2.0.211.58 (tested) | playing; the game compiles the mods' C# itself |
| Python | 3.8 or later, standard library only | `tools/validate_mods.py`, `tools/build_release.py` |
| Unity Editor | the version in `fx/BUNDLE_PROVENANCE.json` (`unity`), Windows build support | rebuilding the shader bundle only |
| Qud Shader Library | Steam Workshop 3822020203 (tested 1.2.0) | running the effects mod; not needed to build |

No compiled DLL is produced or needed: Caves of Qud compiles each mod's `Code/*.cs` at start-up.

## Static checks

```
python tools/validate_mods.py
```

Checks manifests, XML well-formedness, texture references and asset hashes of the gameplay catalogue, the evolution
graph rules (one parent per form, at least two primary branches per species, at least four transformations per
branch), licence files and the absence of binaries. It prints the catalogue counts. A pass is static evidence only.

## Install ZIPs

```
python tools/build_release.py [--out dist] [--only QudEvolutionBenchmark] [--suffix=-rc1]
                              [--stem QudEvolutionBenchmark=CavesOfCultivation]
```

Writes one deterministic ZIP per mod folder (`<Folder>-<Version>.zip`, single root folder) and `SHA256SUMS.txt`.
Unity `.meta` files, `.gitkeep` and Python caches are left out. The archive layout (entries sorted by path, fixed
1980-01-01 timestamps, mode 0644, DEFLATE level 9, no directory entries) is the one used for the published release
archives: built from this repository's files with CPython 3.13 / zlib 1.3.1 on Windows,
`python tools/build_release.py --stem QudEvolutionBenchmark=CavesOfCultivation` produces the three 0.5.7 release
archives (`CavesOfCultivation-0.5.7.zip`, `QebCelestialFx-0.5.4.zip`, `QebXuanhuanVisual-0.5.6.zip`) byte for byte (the
generated `SHA256SUMS.txt` lists them in folder order). The 0.5.4 preview archives were built the same way with
`--suffix=-UNVERIFIED`. Other Python or zlib
versions may compress differently; the extracted files are the same either way. (Write `--suffix=...` with `=` when
the suffix starts with a dash.)

## Shader bundle (effects mod)

`mods/QebCelestialFx/Bundles/windows/qebfx_windows` is a Unity asset bundle named `qebfx` that holds the project's
own shaders: `fx/shaders/QebFx.cginc` and every `.shader` under `fx/shaders/qeb/` (base family shaders, per-matter
variants, motif variants, status). Its SHA-256, size, Unity version and the SHA-256 of every source it was built from
are in `fx/BUNDLE_PROVENANCE.json`. Qud Shader Library loads it through `mods/QebCelestialFx/ShaderEffects.xml`.

To rebuild it:

1. Create an empty Unity project with the Unity version from `fx/BUNDLE_PROVENANCE.json` and Windows standalone
   build support.
2. Copy `fx/shaders/QebFx.cginc` (and its `.meta`) and the folder `fx/shaders/qeb/` (with its `.meta` files, which
   keep the asset GUIDs stable) to `Assets/QebFx/` of the project, keeping the layout, so that the shaders sit under
   `Assets/QebFx/qeb/`.
3. Copy `fx/editor/QebFxLab.cs` to `Assets/Editor/`.
4. Build: start the editor service in batch mode
   `Unity -batchmode -projectPath <project> -executeMethod QebFxLab.Serve -requests <folder> -logFile <log>`, then
   drop a request file `<id>.req.json` into `<folder>` with
   `{"id": "<id>", "kind": "build", "shaderFolder": "Assets/QebFx/qeb", "bundle": "qebfx", "outDir": "<output folder>"}`;
   the answer `<id>.done.json` lists the built file `<output folder>/windows/qebfx_windows`. Create a file named
   `server.stop` in `<folder>` to stop the service. (The service builds every shader under the folder with
   `BuildAssetBundles`, chunk-based compression, strict mode, one bundle per installed platform.)
5. Copy `windows/qebfx_windows` to `mods/QebCelestialFx/Bundles/windows/`.

Compiling the 230 shaders takes a long time on the first build (tens of minutes; Unity caches compiled programs for
later builds). A rebuilt bundle is functionally equivalent but not byte-identical to the published one.

**Untested from a public checkout.** The procedure above is derived from `fx/editor/QebFxLab.cs` and the project's
own build script; the published bundle was built that way in the project's workspace, but the steps have not been
repeated from a clean checkout of this repository. Reports are welcome.

## What is not in this repository

The project was developed in a private workspace with game-automation harnesses, art generators and research notes
that depend on unpublished design data and on local installations. They are not published. In particular:

- the art generators (the published PNGs are their output, CC0);
- the in-game test harnesses and save fixtures (they drive a private test build of the game);
- the generators of `EvolutionCatalog.xml`, `EvoAnimCatalog.xml`, `RecipeFx.xml`, `EvolutionRecipe.xml` and
  `EvolutionFx.xml` (the generated files are published; edit them directly or regenerate with your own tools);
- development-only shaders (lab renders and probes).
