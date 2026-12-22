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
- `TuyaDeviceService`: seznam zařízení, status, funkce, specifikace zařízení, logy zařízení, statistiky spotřeby, diagnostika statistik, posílání commandů, cache.
- Přepočet status hodnot: `cur_power` se vrací dělené 10 (např. `527` -> `52.7`).

## Endpointy
Base route: `api/iot_tuya`
- `GET /devices` (AllowAnonymous)
- `GET /devices/{deviceId}/status` (AllowAnonymous)
- `GET /devices/{deviceId}/functions` (AllowAnonymous)
- `GET /devices/{deviceId}/specifications` (AllowAnonymous)
- `GET /devices/{deviceId}/logs` (AllowAnonymous)
- `GET /devices/{deviceId}/statistics/types?code=add_ele` (AllowAnonymous)
- `GET /devices/{deviceId}/statistics/total?code=add_ele` (AllowAnonymous)
- `GET /devices/{deviceId}/statistics/quarters?start_time=...&end_time=...&code=add_ele` (AllowAnonymous)
- `GET /devices/{deviceId}/statistics/hours?start_time=...&end_time=...&code=add_ele` (AllowAnonymous)
- `GET /devices/{deviceId}/statistics/days?start_time=...&end_time=...&code=add_ele` (AllowAnonymous)
- `GET /devices/{deviceId}/statistics/weeks?start_time=...&end_time=...&code=add_ele` (AllowAnonymous)
- `GET /devices/{deviceId}/statistics/months?start_time=...&end_time=...&code=add_ele` (AllowAnonymous)
- `GET /devices/{deviceId}/statistics/diagnostics?start_time=...&end_time=...&code=add_ele` (AllowAnonymous)
- `POST /devices/{deviceId}/commands`

## Standardizace odpovědí statistik
- Úspěch:
  - `success`, `device_id`, `code`, `unit`, `data`
- Chyba:
  - `success=false`, `device_id`, `code`, `error.code`, `error.message`, `error.tuya_code`, `error.tuya_message`
- Diagnostika:
  - `success`, `device_id`, `code`, `diagnostics` (kroky ověření + Tuya error kódy)

## Ověřené Tuya endpointy (test 2026-12-20, zařízení `bf6a10132185b1753cn4cz`)
- `GET /v1.0/devices/{device_id}/all-statistic-type?code=add_ele`
  - Tuya odpověď: `success=false`, `code=28841101`, `msg="No permissions. This API is not subscribed."`
- `GET /v1.0/devices/{device_id}/statistics/total?code=add_ele`
  - Tuya odpověď: `success=false`, `code=28841101`, `msg="No permissions. This API is not subscribed."`
- `GET /v1.0/devices/{device_id}/statistics/days?code=add_ele`
  - Tuya odpověď: `success=false`, `code=28841101`, `msg="No permissions. This API is not subscribed."`
- `GET /v1.0/devices/{device_id}/statistics/months?code=add_ele`
  - Tuya odpověď: `success=false`, `code=28841101`, `msg="No permissions. This API is not subscribed."`

Důsledek: cloud projekt aktuálně nemá předplacené/oprávněné statistické API. Endpointy vrací standardizované chybové odpovědi a detailní diagnostiku.

## Poznámka k oficiální dokumentaci
V aktuální veřejné dokumentaci Tuya Smart Control (`tuya.ai/developer/docs`) je pro statistiky popsán také `end-user` model (`/v1.0/end-user/statistics/hour/config` a `/v1.0/end-user/statistics/hour/data`). Tato služba implementuje zařízení-orientované cesty požadované zadáním (`/v1.0/devices/{device_id}/statistics/*`) a diagnostika vrací přesné Tuya kódy pro daný projekt/region/oprávnění.

## Konfigurace
Sekce `Tuya` v `appsettings*.json`:
- `BaseUrl` (default `https://openapi.tuyaeu.com`)
- `AccessId`
- `AccessSecret`
- `Uid`
- `DeviceListCacheSeconds`
- `FunctionsCacheMinutes`
- `TimeoutSeconds`
