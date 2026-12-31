# G-code Import and Preview Guide — Unified Interpreter

## Import and preview
The external preview facade now delegates to the single Core-layer `UnifiedGCodeInterpreter`. Parsed motion coordinates are transformed to machine-space millimetres before the 3D preview and simulation frames are built. Source-line mapping is retained.

## Supported modal semantics
- Units: G20/G21; absolute/incremental endpoint modes: G90/G91.
- Arc-center modes: G90.1/G91.1.
- Planes: G17 XY, G18 XZ, G19 YZ.
- Motion: G0/G1/G2/G3 with plane-correct I/J, I/K, J/K or R arcs.
- Work systems: G54–G59. G54 defaults to zero when no explicit table is supplied; G55–G59 require explicit offsets in `UnifiedGCodeOptions.WorkOffsets`.
- Local and temporary offsets: G52, G92 and G92.1.
- Tool length: G43 Hn / G49 using explicit `ToolLengthOffsets` data.
- Cutter compensation: G40/G41/G42 with explicit D register diameter data; current implementation is limited to linear G17 segments and emits a lead-in segment. Complex corner joins, lead-out planning and other planes are not certified.
- Drilling: G80, G81, G82 and G83 in G17, with R/Z/F, P dwell, Q peck, and G98/G99 return behavior. G82 dwell duration is retained as a warning/metadata and is not included in time estimates. G83 is capped at 100,000 peck segments.
- Common M3/M4/M5, M2/M30 and manual M6/T metadata. No physical I/O occurs.

## Coordinate contract
- The interpreter maintains programmed coordinates and transformed machine-space coordinates separately.
- Work offset, local G52, temporary G92 and tool-length values are applied in a deterministic transform before preview moves are emitted.
- The UI preview consumes the transformed move positions; DRO/playback frames therefore follow the transformed preview coordinates.
- Work offset and tool tables must be explicitly supplied for non-default records. Missing data is a parser error, not a guessed zero.
- G92.2/G92.3, G53, macros, subprograms, probing, automatic tool changing, continuous rotary kinematics and machine execution remain unsupported.

## Important limits
- Cutter compensation is currently restricted to simple linear G17 segments. It is not a full industrial contour-compensation planner and does not resolve complex corners, self-intersections or all lead-out conditions. Treat such files as unsupported for machine use.
- G82 dwell is not time-simulated.
- The interpreter is not a complete Mach3 dialect implementation. Controller-specific macros, plugins and vendor extensions are not implemented.
- Preview does not validate machine travel, fixture/holder collision, actual homing, electrical safety or controller compatibility.
- The interpreter is pure offline software. No serial, USB, LPT, motor pulses, spindle, coolant or physical E-STOP outputs are enabled.
