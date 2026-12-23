# Контекст проекта — 9 сентября 2026

Unity 6000.6.0f1, URP 17.6.0, Input System 1.20.0, NGO 2.13.2, встроенный Transport 6.6.0. Рабочая сцена: Assets/TradeWinds/Scenes/FirstVoyage.unity. Runtime/editor разделены стандартными Assembly-CSharp и Assembly-CSharp-Editor.

## Архитектура

- Core/ShipSimulation.cs — воспроизводимая модель корабля, штурвала, паруса и волн. ShipController связывает её с Transform и обновляет судно перед персонажами в FixedUpdate.
- DeckPlayer — ввод, камеры, меню. ShipActor — CharacterController, прыжок, режимы палубы/берега/лестницы. DeckMotor остаётся прежней математической моделью; его тесты не проверяют нынешнюю физику Unity.
- ShipPlatformZone переключает родителя игрока с сохранением мировой позиции. LadderInteraction выключает CharacterController на время карабканья и восстанавливает его на выходе.
- PickableItem/PlayerInteraction/CargoHold — физические грузы, луч 2,5 м, HoldPoint, вес, бросок и кинематическое крепление. ShipPhysicsSetup создаёт оснастку, стартовый причал и три ящика при запуске.
- CoopSession — команды ввода и снимки 20 раз/с через NGO CustomMessagingManager, максимум четыре игрока. NetworkObject/NetworkTransform не используются. Протокол 3: локальные координаты на корабле, мировые на берегу и для свободных грузов; состояния aboard/climbing, массив CargoPose.
- Только хост считает контроллеры, лучи взаимодействия, физику и занятость предметов. Клиент не передаёт позицию или результат подбора. Таймаут ввода 0,35 с; отключение освобождает штурвал и груз. Реплики грузов кинематические.
- HarborSetup/Gangway — швартовка (Docs/Mooring.md); TradeVoyage/TradeManager — контракты (Docs/Trade.md); StormVoyage/StormManager — шторм, течи, помпа (Docs/Storm.md). Правила в Core, протокол сети — 9. Верфь, рынок и CampaignStore (сохранение) — Docs/Economy.md. SnapshotTimeline — воспроизведение снимков у клиента (Docs/CoopPlaytest.md).
- SailorAvatar — оригинальные стилизованные матросы из общих мешей, палитра через MaterialPropertyBlock, анимация ходьбы и переноса. Своя модель в первом лице видна только в тенях.
- PrototypeWorld/PrototypeSetup — генерация и сохранение геометрии FirstVoyage. Меши/материалы хранятся в Generated; мир виден до Play. Физическая оснастка добавляется при запуске. Editor-меню Play First Voyage фиксирует сцену запуска.
- CoastalSea/CoastalSky — вода, рябь, блики, небо и облака. PrototypeHud — русский IMGUI-интерфейс.

## Проверка

Unity MCP в доступных инструментах не найден. Editor и Windows-сборка работают. NGO 2.7.0 заменён после подтверждённых ошибок EntityId в Unity 6.6.

Чтобы не мешать открытой пользовательской сцене, сборки проверяются в TestResults/ValidationProject — копии Assets, Packages и ProjectSettings. Не копировать её Generated assets или сцену поверх основной: GUID могут отличаться. Итоговый EXE с соседними файлами копируется в Builds/Windows.

VoyageSmokeTest работает только по явному аргументу --voyage-smoke в Development Build. Режим systems проверяет реальные CharacterController/Rigidbody, режимы host/client — ввод и сеть в отдельных процессах. Итоговые результаты и ограничения: Docs/Validation.md.

## Объём

Второй этап начат: кооп, физические грузы, лестница к стартовому причалу и небольшой участок суши. Падение глубоко под воду возвращает игрока/груз на корабль. Торговля, контракты, плавание, ремонт, звук, Steam-лобби и сохранение рейса впереди. Остальные острова пока декоративные. Не выдавать локальную проверку двух процессов за проверку четырёх ПК или работы при задержках.

Исходные продуктовые документы — Docs/Source. Детали взаимодействия и подключения компонентов — Docs/ShipInteractions.md.

## Обновление — 11 сентября 2026
FirstVoyage содержит два готовых острова в группе Completed islands, 236 статических коллайдеров, и обновлённую прозрачную воду CoastalSea. IslandSceneDeployer в этой сцене не запускается: модели уже сохранены в сцене. ShipController.detailedIslandRoots задаёт геометрию для проверки корпуса; круговое ограничение осталось только у третьего старого острова. Меню подключения: FirstVoyageIntegrationSetup. Текущая сборка Builds/IntegratedVoyage/FirstVoyage.exe. Результаты и ограничения: Docs/FirstVoyageIntegration.md.
