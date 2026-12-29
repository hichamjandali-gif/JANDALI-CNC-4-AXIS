# G-code Import and Preview Guide

## Import
1. Open the Machine Control screen.
2. Choose **Load External G-code**.
3. Select a supported text program: `.nc`, `.tap`, `.gcode`, `.ngc`, `.cnc`, or `.txt`. The current preview import limit is 20 MB.
4. Review the parser result and any compatibility warnings.
5. Use source-line selection, Play, Step Back and Step Forward to inspect the parsed preview.
6. Use optional travel / holder verification only with measured values. Empty travel-limit fields mean that no limit is checked for that axis.

## Recognized common commands
The current common ISO-style preview parser recognizes:
- G0 / G1 linear rapid and feed moves.
- G2 / G3 XY-plane arcs (G17), using I/J or R forms.
- G20 / G21 units; G90 / G91 distance mode.
- G90.1 / G91.1 arc-center distance modes.
- Common comments, line numbers, checksums and common modal metadata.

## Unsupported or limited semantics
The parser is not a universal interpreter for every CAM dialect. Current documented limitations include:
- Non-zero A-axis moves are rejected; rotary toolpath execution is not supported.
- G18/G19 arcs, canned cycles, macros, probing, machine-coordinate moves and cutter compensation are rejected.
- G54–G59 and G43/G49 may be recognized as metadata with warnings, but work offsets and tool-length compensation are not applied by the external preview parser.
- M6/T are manual tool metadata only, not automatic tool changes.
- Proprietary commands and unsupported modal combinations must be treated as unsupported, not assumed safe.

## What preview does not do
- It does not execute G-code or send commands to a controller.
- It does not establish actual machine position, homing, work offsets, tool length, stock setup, travel limits, collision clearance or spindle state.
- A visually plausible path is not proof that the source program is safe.
- Playback is a software visualization only.

## Before any future machine use
Do not use this release to run a CNC machine. A future hardware-enabled release would require a separately approved controller integration, verified post-processor/dialect, exact machine setup, independent safety chain, and staged commissioning.
