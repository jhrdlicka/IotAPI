# Tuya Service

## Implementace
- Device service: `src/IoTAPI/Services/TuyaDeviceService.cs`
- API klient: `src/IoTAPI/Services/TuyaApiClient.cs`
- Token service: `src/IoTAPI/Services/TuyaTokenService.cs`
- Signature service: `src/IoTAPI/Services/TuyaSignatureService.cs`
- Controller: `src/IoTAPI/Controllers/iot_tuyaController.cs`

## Co služby dělají
- `TuyaTokenService`: získání/obnova tokenu, in-memory token state.
- `TuyaSignatureService`: výpočet HMAC-SHA256 podpisu pro Tuya API.
- `TuyaApiClient`: signed requesty, retry po 401, zpracování API obálky.
- `TuyaDeviceService`: seznam zařízení, status, funkce, posílání commandů, cache.

## Endpointy
Base route: `api/iot_tuya`
- `GET /devices` (AllowAnonymous)
- `GET /devices/{deviceId}/status` (AllowAnonymous)
- `GET /devices/{deviceId}/functions` (AllowAnonymous)
- `POST /devices/{deviceId}/commands`

## Konfigurace
Sekce `Tuya` v `appsettings*.json`:
- `BaseUrl` (default `https://openapi.tuyaeu.com`)
- `AccessId`
- `AccessSecret`
- `Uid`
- `DeviceListCacheSeconds`
- `FunctionsCacheMinutes`
- `TimeoutSeconds`
