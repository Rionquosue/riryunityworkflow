# RiryTools

Source of `com.riry.rirytools`, editor-only workflow tools for Unity 2022.3 LTS.

Overall structure of this repository is defined in [filestructure.md](docs/filestructure.md)
menu structure is defined in [menustructure.md](docs/menustructure.md)
Rules for how to code for or maintain this repository are in [instructions](docs/instructions)

this repository contains two major components.
1. The main Rirytools codebase
2. The face tracking emulation playback codebase

Install it from the VRChat Creator Companion: **Settings > Packages > Add Repository** and enter
`https://rionquosue.github.io/rirytools_vpm/index.json`.

All documentation in this directory is stored as markdown and will be used to publish more readable documentation [here](`https://github.com/Rionquosue/rirytools_vpm`)

Related repositiories:
[VPM Repo](https://github.com/Rionquosue/rirytools_vpm)
[VRCFT-Emulator](https://github.com/Rionquosue/VRCFT-FtEmuCompanion)
[Animator templates](https://github.com/Rionquosue/riryanimatortemplates)

Releases are automated, pushes to `main` drop a main release, pushes to the `beta` branch create a beta release +1 v. Beta features may be unstable or unusable.

This tool is written with machine assistance. See [AI-manifesto](docs/ai-manifesto.md) for information on my AI stance.

main contains only stable tools. beta contains untested or unreviewed code, betastaging contains code that is getting staged for beta but not quite ready for beta yet.

All code staged here is also mirrored on my personal git server, just in case.