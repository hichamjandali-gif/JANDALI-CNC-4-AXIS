# Controller Compatibility Matrix

## Status definitions
- **Offline profile / simulation:** configuration can be selected or inspected; no controller I/O is implied.
- **Software protocol component:** parser/transport abstractions or loopback tests exist; this is not physical board validation.
- **Physical operation:** requires exact hardware/firmware identification, electrical review, independent safety validation, and an explicitly authorized future release. No controller is approved for physical motion by this release.

| Controller / family | Current software status | Axis claim | Physical status / limitation |
|---|---|---|---|
| Generic GRBL / GRBL 1.1-style serial | Protocol parsing, serial abstraction and loopback/simulated integration exist in the development phases; physical serial command path remains hard-locked | Standard GRBL on common Uno-class boards is generally XYZ (3 axes) | Not approved for motor motion. Exact board, firmware fork, pins, limits and safety chain must be verified. Do not assume A-axis support. |
| GRBL forks advertising 4 axes | Not certified by this project | Depends on exact firmware and board | Unsupported until exact firmware source/version, axis mapping, real-time behavior and safety inputs are tested. |
| LPT Green / LPT Blue profiles | Descriptive profile files only | Profile metadata is not proof of axis capability | No validated parallel-port driver or physical I/O path in this release. |
| USB RnR Red | Descriptive profile only | Depends on vendor hardware/plugin | Requires the supported vendor/plugin stack; no undocumented direct USB protocol is implemented or claimed. |
| USB AKZ250 | Descriptive profile only | Depends on exact board revision and supported plugin | Requires vendor documentation and a verified integration; not physically enabled. |
| Custom profile | Validated configuration data only | User-defined metadata | A valid JSON profile does not make pins, voltage levels, isolation, firmware or motion safe. |

## Mandatory evidence before any physical controller can be enabled
1. Exact manufacturer, model, board revision and serial/interface details.
2. Firmware name, version, build/source hash and confirmed axis capabilities.
3. Manufacturer pinout and electrical specifications; signal voltage/current and isolation verified.
4. Limit/home input wiring, polarity, fault behavior and cable-disconnect behavior measured.
5. Independent hardwired E-STOP and drive STO / energy-removal design reviewed and validated by a qualified professional.
6. Controlled commissioning plan, risk assessment, test records and explicit software release authorization.

**Important:** Board profiles are descriptive configuration records. They are not vendor certification, driver installation, protocol proof or permission to energize a machine.
