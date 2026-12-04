# Локальный протокол v1

Studio запускает Core с аргументом `--desktop-pipe <id>`. Режим симуляции запускает Core с аргументом `--mock-pipe <id>`. Сервер слушает `WinTkaa.M03.<id>`, где ID состоит из 32 строчных шестнадцатеричных символов. Сокеты, сеть и командные строки от клиента в протоколе отсутствуют.

| Поле кадра | Формат |
| --- | --- |
| Длина | 4 байта, unsigned little-endian, длина JSON в байтах |
| Тело | UTF-8 JSON, 1–65 536 байт, ограничение глубины 16 |
| Запрос | `protocolVersion`, `requestId`, `operation`, `payload` |
| Ответ | `protocolVersion`, `requestId`, `result`, `errorCode` |

Клиент проверяет корреляцию по `requestId`. У запросов реализованных операций `payload` — пустой объект. Поля конверта и типы проверяются строго. Повторяющиеся ключи отклоняются. При неправильном размере кадра сервер закрывает канал до выделения памяти под тело. После первого байта на остальную часть кадра отводится 5 секунд. Studio даёт каждому запросу 8 секунд на очередь, подключение и обмен. Локальные ошибки транспорта и дедлайна обрабатываются отдельно от ответа Core.

| Операция | Результат |
| --- | --- |
| GetStatus | Режим `desktop` или `mock` и фаза сессии |
| GetCapabilities | Доступность операций как `readOnly`, `mock` или `unavailable` |
| ListMonitors | Дисплеи Windows в режиме `desktop`, два демонстрационных дисплея в режиме `mock`. |
| GetDesktopSnapshot | В режиме `desktop` возвращает дисплеи, привязанные к ним панели с ролью и DPI, а также глобальное состояние автоскрытия `autoHide`. Значение `null` означает, что состояние неизвестно. |
| Остальные 11 операций мастер-плана | `UnsupportedOperation` |

Коды ответа Core — InvalidJson, InvalidRequest, UnsupportedVersion, InvalidPayload, UnknownOperation, UnsupportedOperation. При ошибке `result` равен `null`. Когда ID невозможно извлечь или проверить, `requestId` тоже равен `null`. Ошибки клиента InvalidResponse, TransportUnavailable и Timeout используются внутри Studio. События Core записываются в stderr как JSON. Studio пишет события в `Trace` и отдаёт их в stderr в дымовом режиме. Содержимое запросов в журнал не записывается.

[Схема запроса](../shared/protocol/request-v1.schema.json) · [Схема ответа](../shared/protocol/response-v1.schema.json) · [Общие тестовые примеры](../shared/protocol/fixtures-v1.json)
