# Third-party notices

QuackLight's own source code is licensed GPL-2.0-or-later (see `LICENSE`).

The released program, `QuackLightSetup.exe`, combines that code with the components below. Because it contains
Apache-2.0 and GPL-3.0 code, the released program as a whole is distributed under the terms of **GPL-3.0** (version 3 only, because the
ChibiOS kernel is). The licence texts are `GPL-3.0.txt` and `Apache-2.0.txt`, in the folder `LICENSES` of the
repository and next to the installed program. The source code for everything in the program is the repository
<https://github.com/ITViking-FIN/quacklight>, plus the pinned upstream revisions named in its
`tools/wsl-build-qmk.sh`.

## In the keyboard firmware (embedded in the setup program and written to the keyboard)

| Component | Copyright | Licence |
|---|---|---|
| [QMK Firmware](https://github.com/qmk/qmk_firmware) | the QMK contributors | GPL-2.0-or-later |
| [QMK port for the Ducky One 3 RGB](https://github.com/qmk/qmk_firmware/pull/26499) (`firmware/qmk/keyboards/ducky/one3/rgb`, modified here) | doombadroid | GPL-2.0-or-later |
| [ChibiOS](https://www.chibios.org) (RT kernel, HAL) | Giovanni Di Sirio and contributors | GPL-3.0-only (kernel), Apache-2.0 (HAL) |
| [ChibiOS-Contrib](https://github.com/ChibiOS/ChibiOS-Contrib) (Nuvoton NUC126 support) | the ChibiOS-Contrib contributors | Apache-2.0 / GPL-3.0, per file |

## In the Windows program

| Component | Copyright | Licence |
|---|---|---|
| [ducky-one3-isp](https://github.com/mdmower/ducky-one3-isp): `app/QuackLight/Isp.cs` is a C# port of its `tools/isp.py` | mdmower | GPL-2.0-or-later |
| [HidSharp](https://www.zer7.com/software/hidsharp) 2.1.0 | James F. Bellinger | Apache-2.0 |
| [.NET runtime, WPF and Windows Forms](https://github.com/dotnet) (bundled so that no .NET installation is needed) | .NET Foundation and contributors | MIT; their own third-party notices are at <https://github.com/dotnet/runtime/blob/main/THIRD-PARTY-NOTICES.TXT> |

## Not included

Ducky's own firmware is proprietary and is not part of this repository or of the released program.
QuackLight is an independent project; it is not made, endorsed or supported by Ducky.
