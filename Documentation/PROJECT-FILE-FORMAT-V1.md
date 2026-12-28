# JANDALI CNC Project File Format — Version 1

**Extension:** `.jcnc`  
**Encoding:** UTF-8 JSON  
**Schema marker:** `schemaVersion: 1`

## Document contract

| Field | Meaning |
|---|---|
| `schemaVersion` | Required format version. Version 1 is supported. Unknown versions are rejected without modifying the source file. |
| `applicationVersion` | App version that last wrote the document. |
| `createdUtc`, `modifiedUtc` | ISO-8601 timestamps. |
| `units` | `mm` or `inch`; dimensional values in geometry, stock and tool definitions use this unit. |
| `grid` | Grid visibility, snap state and positive grid spacing. |
| `shapes` | Drawing primitives with stable GUIDs, enum type, start/end points, rotation and arc sweep. |
| `stock` | Optional material label and optional length/width/height. Null means not specified; values are never inferred. |
| `tools` | Tool GUID, name, type, diameter, flute count and optional cutting length. |
| `operations` | Operation GUID, name/type, optional tool reference, enabled state and numeric parameter map. |

## Shape encoding

Supported shape enum names are `Line`, `Rectangle`, `Circle`, and `Arc`. Each shape stores `id`, `type`, `start`, `end`, `rotationDegrees`, and `sweepAngleDegrees`. Coordinates and dimensions must be finite; zero-size geometry is rejected; arc sweep must be in the range (0, 360].

## Validation and recovery rules

- The entire document is validated before it can replace the active drawing.
- Duplicate shape/tool/operation IDs, invalid references, non-finite numbers, invalid units, invalid grid spacing, and invalid dimensions are rejected.
- The application does not auto-upgrade unknown schema versions.
- Saves write and flush a temporary file before replacing the target.
- Before an existing target is replaced, it is backed up as `<project>.jcnc.bak`.
- Backup recovery loads the backup in memory and requires Save As; it does not overwrite the source project automatically.

## Unit conversion

Changing the project unit system converts geometry coordinates, grid spacing, optional stock dimensions, tool diameter and cutting length so the physical size is preserved. Operation parameter maps are retained verbatim because their dimensional meaning is operation-specific and will be formalized with the CAM schema in a later phase.

## Example

```json
{
  "schemaVersion": 1,
  "applicationVersion": "0.1.0",
  "createdUtc": "2026-12-28T00:00:00+00:00",
  "modifiedUtc": "2026-12-28T00:00:00+00:00",
  "units": "mm",
  "grid": { "visible": true, "snap": true, "spacing": 5 },
  "stock": { "material": "Aluminium", "length": null, "width": null, "height": null },
  "tools": [],
  "operations": [],
  "shapes": [
    {
      "id": "c0d7b85a-07f6-4d4f-9f2d-c6d3db8e91c1",
      "type": "Line",
      "start": { "x": 0, "y": 0 },
      "end": { "x": 25, "y": 0 },
      "rotationDegrees": 0,
      "sweepAngleDegrees": 90
    }
  ]
}
```
