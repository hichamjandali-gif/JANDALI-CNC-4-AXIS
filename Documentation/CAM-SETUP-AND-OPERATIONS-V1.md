# CAM Setup and Operation Data — Version 1

## Coordinate and safety convention

- Project units are either `mm` or `inch`.
- Stock length, width and height are explicit positive dimensions in project units.
- Work-origin X/Y/Z are explicit coordinates of the chosen work zero, entered by the operator.
- The current Phase 9 UI defines Z0 as the stock top face. Positive operation depth moves into the stock (negative work-Z direction).
- Clearance height and Safe Z are positive distances above Z0. Safe Z must be strictly greater than clearance height.
- The application does not infer stock, origin, safe heights, or material from 2D drawing geometry.
- An enabled operation cannot pass CAM validation without all stock dimensions, work-origin coordinates, clearance height and safe height.

## Persisted project fields

The existing `.jcnc` project JSON document contains these additive optional fields:

### `cam`

- `workOriginX`, `workOriginY`, `workOriginZ`: explicit finite coordinates.
- `clearanceHeight`, `safeHeight`: explicit positive heights above work Z0.

### Tool additions

Each `tools[]` record additionally stores:
- `cornerRadius`, `tipAngleDegrees`
- `feedRate`, `plungeRate` (project units per minute)
- `spindleSpeedRpm`
- `maxStepDown`, `maxStepOver`

Geometry type must be one of `EndMill`, `BallNose`, `Drill`, or `FaceMill`. Enabled operations require valid positive cutting length, feed, plunge, RPM and max step-down. Profile, Pocket and Facing tools additionally require max step-over; a Drill tool does not require lateral step-over. Max step-down cannot exceed cutting length; max step-over cannot exceed diameter.

### Operation additions

Each `operations[]` record additionally stores:
- `order`: unique positive integer among enabled operations.
- `depth`, `stepDown`, `stepOver`, `peckDepth`, `stockToLeave`.

Supported types:
- `Profile`: contour/profile cut; requires depth, step-down and step-over.
- `Pocket`: pocket operation data; requires depth, step-down and step-over smaller than tool diameter.
- `Drilling`: drilling data; requires depth, step-down and positive peck depth no greater than total depth.
- `Facing`: facing operation data; requires depth, step-down and step-over.

Operation depth cannot exceed explicit stock height. Step-down cannot exceed total depth or tool maximum step-down. Step-over cannot exceed tool diameter or tool maximum step-over. All numeric values must be finite.

## Validation boundary

Phase 9 stores and validates CAM setup/operation data and provides deterministic depth-pass planning. It does not generate toolpath geometry, G-code or controller commands. Step-over values are validated parameters only; they are not yet converted into cutter-center path offsets.

## Unit conversion

When project units change between mm and inch, a converted project copy is built and validated before replacing the active project, so a failed conversion leaves the source unchanged. Geometry, stock, work-origin coordinates, safe heights, tool dimensions, linear feed/plunge rates, and operation depth/pass dimensions are scaled. Spindle RPM and opaque operation parameter maps are retained unchanged. Opaque parameters remain unchanged because their dimensional meaning is not typed yet.
