# IotAPI Workflow – administrátorský průvodce

## Účel

Workflow modul každých `intervalSeconds` sekund vyhodnocuje pravidla nad posledními vzorky zařízení `iot_sample`. Pokud jsou splněny, vytvoří úkol `iot_task` pro cílové zařízení. Workflow lze nejprve otestovat v režimu `dryRun` bez vytvoření tasku.

Modul změnu `iot_device`, `iot_sample` ani `iot_task` nepřeruší. Workflow pouze používá jejich existující záznamy.

## Oprávnění

GET endpointy `/api/workflows` jsou podle konvence IotAPI veřejné. Vytvoření, změna, zapnutí, vypnutí, smazání i ruční vyhodnocení vyžadují přihlášení s rolí `SystemAdministrator`.

```csharp
[UserRole(UserRoles.SystemAdministrator)]
```

## Životní cyklus workflow

1. Vytvořte workflow jako vypnuté (`enabled: false`).
2. Ověřte je pomocí `/evaluate` s `dryRun: true`.
3. Prohlédněte výsledky jednotlivých podmínek.
4. Zapněte workflow přes `/enable`.
5. Sledujte stav a historii běhů.

Worker kontroluje workflow každých 5 sekund. Skutečný interval vyhodnocení určuje `intervalSeconds`, minimálně 5 sekund. Časy v databázi a výsledcích jsou UTC.

## REST rozhraní

| Metoda | Endpoint | Význam |
|---|---|---|
| GET | `/api/workflows` | Seznam workflow |
| GET | `/api/workflows/{id}` | Detail workflow |
| POST | `/api/workflows` | Vytvoření |
| PUT | `/api/workflows/{id}` | Úplná změna definice |
| PUT | `/api/workflows/{id}/enable` | Zapnutí |
| PUT | `/api/workflows/{id}/disable` | Vypnutí |
| DELETE | `/api/workflows/{id}` | Smazání |
| POST | `/api/workflows/{id}/evaluate` | Okamžité vyhodnocení |
| GET | `/api/workflows/{id}/runs` | Historie běhů |
| GET | `/api/workflows/{id}/state` | Aktuální stav podmínek |

## Vytvoření workflow

```http
POST /api/workflows
Content-Type: application/json
```

```json
{
  "name": "Chladnička – vysoký příkon",
  "description": "Vytvoří task, pokud je příkon dlouhodobě nad 100 W.",
  "enabled": false,
  "intervalSeconds": 60,
  "timezone": "Europe/Prague",
  "definition": {
	"operator": "all",
	"conditions": [
	  {
		"key": "high-power-5m",
		"type": "sample_duration",
		"deviceCode": "HA.sensor.smart_plug_lednicka_power_2",
		"operator": "greater_than",
		"value": 100,
		"durationSeconds": 300,
		"maxAgeSeconds": 180
	  }
	],
	"trigger": {
	  "mode": "on_transition",
	  "cooldownSeconds": 3600
	},
	"actions": [
	  {
		"type": "create_task",
		"targetDeviceCode": "HA.select.smart_plug_lednicka_indicator_light_mode_2",
		"command": "SET WARNING"
	  }
	]
  }
}
```

Každá podmínka musí mít unikátní `key` a platné `type`. Všechna používaná `deviceCode` musí předem existovat v `iot_device`; workflow zařízení nezakládá.

## Vyhodnocení bez vytvoření tasku

```http
POST /api/workflows/12/evaluate
Content-Type: application/json
```

```json
{
  "dryRun": true
}
```

Výsledek obsahuje:

- celkový výsledek `true`, `false` nebo `null`,
- výsledky jednotlivých podmínek,
- naposledy nalezenou hodnotu a čas vzorku,
- `wouldCreateAction` – zda by se s aktuálním stavem vytvořila akce.

`null` znamená `UNKNOWN`, například chybějící nebo příliš starý vzorek. Workflow v tomto stavu akci nevytvoří.

Pro okamžité provozní spuštění lze použít `dryRun: false`; jeho průběh se uloží do historie běhů a při splnění může vytvořit task.

## Podmínky

### `sample_value`

Porovnává poslední hodnotu zařízení.

```json
{
  "key": "voltage-ok",
  "type": "sample_value",
  "deviceCode": "HA.sensor.smart_plug_lednicka_voltage_2",
  "operator": "between",
  "min": 220,
  "max": 250,
  "maxAgeSeconds": 120
}
```

Podporované operátory:

- `equals`
- `not_equals`
- `less_than`
- `less_than_or_equal`
- `greater_than`
- `greater_than_or_equal`
- `between`
- `outside`

### `sample_duration`

Vyžaduje, aby podmínka hodnoty platila nepřetržitě po zadanou dobu. Mezi jednotlivými cykly se začátek platnosti ukládá do `iot_workflow_state`.

```json
{
  "key": "low-power-10m",
  "type": "sample_duration",
  "deviceCode": "HA.sensor.smart_plug_lednicka_power_2",
  "operator": "less_than",
  "value": 20,
  "durationSeconds": 600,
  "maxAgeSeconds": 180
}
```

### `sample_changed`

Porovnává poslední dva vzorky.

```json
{
  "key": "power-rise",
  "type": "sample_changed",
  "deviceCode": "HA.sensor.smart_plug_lednicka_power_2",
  "direction": "rising",
  "minimumDelta": 50,
  "maxAgeSeconds": 120
}
```

`direction` může být:

- `any`
- `rising`
- `falling`

### `sample_aggregate`

Vyhodnocuje vzorky za poslední časové okno.

```json
{
  "key": "average-power-15m",
  "type": "sample_aggregate",
  "deviceCode": "HA.sensor.smart_plug_lednicka_power_2",
  "windowSeconds": 900,
  "aggregate": "average",
  "operator": "greater_than",
  "value": 80
}
```

Agregace:

- `average`
- `minimum` nebo `min`
- `maximum` nebo `max`
- `sum`

### `time_window`

Omezuje workflow na časové období v nastavené zóně.

```json
{
  "key": "evening-only",
  "type": "time_window",
  "timezone": "Europe/Prague",
  "days": ["Monday", "Tuesday", "Wednesday", "Thursday", "Friday"],
  "from": "18:00",
  "to": "23:30"
}
```

Oknem přes půlnoc lze zadat například `from: "22:00"`, `to: "06:00"`.

## Skládání podmínek

- `operator: "all"` – všechny podmínky musí být splněny.
- `operator: "any"` – stačí jedna splněná podmínka.

Pokud je některá podmínka při `all` neznámá (`UNKNOWN`), celkový výsledek je `UNKNOWN`, dokud není jiná podmínka výslovně `false`.

## Spouštění akcí

### `on_transition`

Výchozí režim. Akce se spustí jen při přechodu celkového výsledku z `false`/`unknown` na `true`.

```json
{
  "mode": "on_transition",
  "cooldownSeconds": 3600
}
```

### `while_true`

Akce se může opakovat, pokud je workflow stále splněno a vypršel cooldown.

```json
{
  "mode": "while_true",
  "cooldownSeconds": 1800
}
```

## Akce `create_task`

Aktuálně jediná podporovaná akce:

```json
{
  "type": "create_task",
  "targetDeviceCode": "HA.select.smart_plug_lednicka_indicator_light_mode_2",
  "command": "SET WARNING"
}
```

Vytvořený task má:

- stav `SCHEDULED`,
- serverový UTC timestamp `scheduled`,
- vazbu na workflow a konkrétní běh workflow,
- běžný endpoint tasků pro následné potvrzení či dokončení.

Pokud již existuje aktivní task stejného workflow, cílového zařízení a commandu, další task se nevytvoří.

## Stav a diagnostika

### Stav workflow

```http
GET /api/workflows/{id}/state
```

Zobrazuje pro každou podmínku:

- poslední výsledek,
- začátek nepřetržité platnosti,
- poslední vzorek,
- čas vzorku,
- čas poslední akce pro workflow.

### Historie běhů

```http
GET /api/workflows/12/runs?take=50
```

Status běhu může být:

- `RUNNING`
- `EVALUATED`
- `NO_ACTION`
- `ACTION_CREATED`
- `FAILED`

Při chybě je uložen `error_message`. Snapshot obsahuje hodnoty a důvody rozhodnutí.

## Architektura persistence

- Controller pouze mapuje HTTP požadavek na `WorkflowService`.
- `WorkflowService` obsahuje business logiku a vyhodnocení podmínek, ale nepoužívá `DBContext` ani neprovádí zápisy.
- Každá entita má vlastní repository: `iot_workflowRepository`, `iot_workflowRunRepository`, `iot_workflowStateRepository`, `iot_sampleRepository`, `iot_deviceRepository` a `iot_taskRepository`.
- Jednotlivé repository nečtou ani nezapisují cizí entity; například workflow repository pracuje jen s `iot_workflow`.
- Zápisové repository používají stejné SignalR notifikace jako ostatní repository vrstvy aplikace (`INSERT`, `UPDATE`, `DELETE`).

## Důležité provozní zásady

- DeviceCode musí být stabilní a musí existovat předem.
- Workflow nemůže vytvořit chybějící zařízení.
- Preferujte `maxAgeSeconds`, aby nebyl použit starý vzorek.
- Začněte vypnutým workflow a použijte dry-run.
- Často opakované vyhodnocení doporučujeme pouze pro menší počet podmínek.
- Worker pracuje s databázovým `locked_until`; databázová migrace musí být provedena před spuštěním nové aplikace.
- Při více aplikacích musí být jejich hodiny synchronizované přes NTP.
- Historii workflow runs je vhodné archivovat/provádět retenci podle provozních potřeb.

## Omezení první fáze

- Podporován je zatím pouze typ akce `create_task`.
- Vnořené skupiny podmínek nejsou podporovány; skládání je pouze globální `all` nebo `any`.
- Definice se ukládá jako JSON a je validována při CRUD i každém spuštění.
- Worker má databázový lease, ale nejde o distribuovanou message queue.
