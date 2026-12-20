# Brager Service

## Implementace
- Service: `src/IoTAPI/Services/BragerService.cs`
- Controller: `src/IoTAPI/Controllers/iot_bragerController.cs`

## Co služba dělá
- Přihlášení do Brager API a správa access tokenu.
- Načtení parametrů modulu a převod na normalizovaný model `BragerStatus`.
- Mapování stavů kotle (`Standby`, `Work`, `Damping`, `Ignition`, `Cleaning`) podle telemetrie.
- Uložení vybraných hodnot do samples (`SaveStatusAsSamplesAsync`).
- Změna režimu TUV (`SetDhwOperatingModeAsync`).

## Endpointy
Base route: `api/iot_brager`
- `GET /status` (AllowAnonymous)
- `POST /status-to-samples` (AllowAnonymous)
- `POST /dhw-operating-mode`

## Konfigurace
Sekce `Brager` v `appsettings*.json`:
- `BaseUrl`
- `Email`
- `Password`
- `ModuleId`
- případně `AuthPath`, `ParametersPath`, `AuthUrl`, `ParametersUrl`
