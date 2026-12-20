# SolaX Service

## Implementace
- Service: `src/IoTAPI/Services/SolaxService.cs`
- Controller: `src/IoTAPI/Controllers/solaxController.cs`

## Co služba dělá
- OAuth token management (cache + lock proti paralelnímu obnovování).
- Volání SolaX Open API s autorizací.
- Validace vstupů (businessType, deviceType, dateType/date, intervals, SN list, requestSnType).
- Jednotný error handling (`SolaxApiException`) a retry při auth problému.

## Endpointy
Base route: `api/solax`
- `GET /plants`
- `GET /devices`
- `GET /plants/realtime`
- `GET /plants/statistics`
- `GET /devices/realtime`
- `GET /devices/history`

## Response obálka
Controller vrací:
- success: `{ success: true, source: "solax", data: ... }`
- error: `{ success: false, source: "solax", error: ... }`

## Konfigurace
Sekce `SolaX` v `appsettings*.json`:
- `BaseUrl` (default `https://openapi-eu.solaxcloud.com`)
- `ClientId`
- `ClientSecret`
- `TimeoutSeconds`
