using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace TradeWinds
{
    public sealed class PrototypeHud : MonoBehaviour
    {
        private ShipController ship;
        private DeckPlayer player;
        private TradeManager trade;
        private StormManager storm;
        private string stormText = "", action = "";
        private ContractBoard board;
        private string boardText = "", tradeText = "", resultText = "";
        private GUIStyle title, label, muted, button, promptStyle;
        private bool lowQuality;
        private UniversalRenderPipelineAsset pipeline;
        private float originalScale, originalShadows;
        private readonly RaycastHit[] hits = new RaycastHit[32];
        private string prompt = "", helmHint = "", heading = "000", speed = "0.0";
        private float nextTextUpdate, confirmUntil;

        public void Initialize(ShipController controller, DeckPlayer deckPlayer, TradeManager tradeManager, StormManager stormManager)
        {
            trade = tradeManager; storm = stormManager;
            ship = controller; player = deckPlayer;
            pipeline = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (pipeline != null) { originalScale = pipeline.renderScale; originalShadows = pipeline.shadowDistance; }
        }
        private void Update()
        {
            if (player == null || Time.unscaledTime < nextTextUpdate) return;
            nextTextUpdate = Time.unscaledTime + 0.08f;
            heading = ship.State.Heading.ToString("000"); speed = (System.Math.Abs(ship.State.Speed) * 1.944).ToString("0.0") + (ship.State.Speed < -0.05 && ship.State.Mooring == MooringPhase.None ? " уз назад" : " уз");
            helmHint = player.AtHelm ? ship.HelmHint : "";
            prompt = ""; action = ""; board = null; DescribeTrade(); DescribeStorm();
            if (player.Paused || player.ExternalView) return;
            var camera = player.View;
            Component target = PlayerInteraction.FindTarget(camera.transform.position, camera.transform.forward, hits);
            if (target is PickableItem item && !item.isCarried)             {
                prompt = "поднять " + item.ItemName + Condition(item);
                if (item.State == CargoState.Secured) action = "[Q] Отвязать";
                else if (item.State == CargoState.Loose && CargoHold.Contains(ship, item.transform.position)) action = "[Q] Привязать груз";
                else if (item.State == CargoState.Loose && ship.OnDeck(item.transform.position)) action = "Не закреплён. Привязать можно в зелёной зоне на носу";
            }
            else if (target is ShipStation station)
                action = station.Leak == ShipStation.Pump
                    ? (storm.State.Water > 0 ? "Удерживайте [E], чтобы откачивать воду" : "Помпа: трюм сухой")
                    : "Удерживайте [E], чтобы заделать течь: " + Percent(1 - storm.State.Leak(station.Leak));
            else if (target is ContractBoard seen) { board = seen; boardText = DescribeBoard(); }
            else if (target is LadderInteraction ladder) prompt = ladder.IsRescueRope ? "зацепиться за канат" : "встать на трап";
            else if (target is HelmInteraction && player.NearHelm) prompt = player.AtHelm ? "отпустить штурвал" : "взяться за штурвал";
        }
        private string Condition(PickableItem item)
        {
            int index = trade.IndexOf(item);
            return index < 0 ? "" : " (состояние " + Percent(trade.State.Condition(index, trade.Clock)) + ")";
        }

        private void DescribeStorm()
        {
            var state = storm.State; double clock = storm.Clock; stormText = "";
            if (state.Approaching(clock)) stormText = "Надвигается шторм! Закрепите груз.";
            else if (storm.Level > 0.05f) stormText = "ШТОРМ. Полный парус расшатывает корпус.";
            int loose = storm.Level > 0 ? storm.UnlashedCrates() : 0;
            if (loose > 0) stormText += "\nНе закреплено ящиков: " + loose;
            if (state.Water > 0.005 || state.OpenLeaks > 0)
                stormText += (stormText.Length > 0 ? "\n" : "") + "Вода в трюме: " + Percent(state.Water) + "   |   течи: " + state.OpenLeaks;
            if (clock - state.FloodedAt >= 0 && clock - state.FloodedAt < 7) stormText += "\nТрюм затопило! Море забирает груз.";
        }

        private void DescribeTrade()
        {
            var state = trade.State; var terms = state.Active;
            tradeText = "Казна: " + state.Money;
            if (terms != null)
            {
                double left = state.TimeLeft(trade.Clock), worst = 1;
                for (int i = 0; i < terms.Count; i++) worst = System.Math.Min(worst, state.Condition(i, trade.Clock));
                tradeText += "\n" + terms.Good.Name + " ×" + terms.Count + " → " + TradeVoyage.Ports[terms.Destination]
                    + "\n" + (left >= 0 ? "Осталось " + Minutes(left) : "Опоздание " + Minutes(-left)) + "   |   груз от " + Percent(worst);
            }
            resultText = "";
            if (!state.HasResult || trade.Clock - state.Result.finishedAt > 20) return;
            var result = state.Result; var closed = TradeVoyage.Contracts[result.contract];
            resultText = "Доставлено: " + result.delivered + " из " + closed.Count + " (" + closed.Good.Name + ")"
                + "\n\nЦена груза:   +" + result.gross
                + "\nПорча и бой:   −" + result.damageLoss
                + "\nОпоздание:   −" + result.lateLoss
                + "\nШтраф за недостачу:   −" + result.missingFine
                + "\n\nИтог рейса:   " + (result.net >= 0 ? "+" : "−") + System.Math.Abs(result.net)
                + "\nВ казне:   " + state.Money;
        }

        private string DescribeShipyard()
        {
            var state = trade.State; string text = "";
            for (int i = 0; i < TradeVoyage.Upgrades.Length; i++)
            {
                var upgrade = TradeVoyage.Upgrades[i]; int cost = state.UpgradePrice(i);
                text += "[" + (i + 1) + "]  " + upgrade.Name + "  " + state.Level(i) + "/" + upgrade.Prices.Length + "   "
                    + (cost < 0 ? "готово" : cost + " монет" + (cost > state.Money ? " (не хватает " + (cost - state.Money) + ")" : ""))
                    + "\n       " + upgrade.Effect + "\n";
            }
            return text + (state.Active != null ? "\nСначала закройте контракт" : "\nНажмите цифру, чтобы купить. В казне: " + state.Money);
        }

        private string DescribeBoard()
        {
            if (board.Shipyard) return DescribeShipyard();
            var terms = trade.State.Active; string text = "";
            if (terms == null)
            {
                for (int i = 0; i < TradeVoyage.ContractsPerPort; i++)
                {
                    var offer = TradeVoyage.Offer(board.Port, i); int index = board.Port * TradeVoyage.ContractsPerPort + i;
                    double demand = trade.State.Demand(index);
                    string market = trade.State.Shortage == index ? "   ДЕФИЦИТ" : demand < 0.9 ? "   рынок насыщен" : "";
                    text += "[" + (i + 1) + "]  " + offer.Good.Name + " ×" + offer.Count + " → " + TradeVoyage.Ports[offer.Destination]
                        + "   " + trade.State.PriceOf(index) * offer.Count + " монет,  " + Minutes(offer.Seconds)
                        + "\n       " + offer.Good.Trait + ", ящик " + offer.Good.Weight.ToString("0") + " кг" + market + "\n";
                }
                return text + "\nНажмите цифру, чтобы взять контракт";
            }
            text = "Контракт: " + terms.Good.Name + " ×" + terms.Count + " → " + TradeVoyage.Ports[terms.Destination] + "\n\n";
            if (board.Port == terms.Destination)
            {
                int count = trade.CountAshore(board);
                text += "На причале: " + count + " из " + terms.Count + "\n" + (count == 0 ? "Вынесите ящики с корабля на причал."
                    : count < terms.Count ? "[E]  Сдать только это. За остальное — штраф." : "[E]  Сдать груз") + "\n";
            }
            else text += "Погрузите ящики и отвезите их в порт назначения.\n";
            return text + "\n[4]  Отказаться от контракта: штраф " + System.Math.Round(terms.Count * trade.State.CratePrice * TradeVoyage.MissingShare);
        }

        private static string Minutes(double seconds) { int value = (int)seconds; return value / 60 + ":" + (value % 60).ToString("00"); }
        private static string Percent(double value) { return System.Math.Round(value * 100) + "%"; }

        private void OnGUI()
        {
            if (ship == null) return;
            if (title == null) CreateStyles();
            float scale = Mathf.Min(Screen.width / 1280f, Screen.height / 720f);
            Matrix4x4 original = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(new Vector3((Screen.width - 1280 * scale) / 2, (Screen.height - 720 * scale) / 2, 0), Quaternion.identity, Vector3.one * scale);
            if (player.Paused) DrawPause();
            else
            {
                Fill(new Rect(24, 654, 220, 42), new Color(0.02f, 0.04f, 0.045f, 0.65f));
                GUI.Label(new Rect(36, 664, 204, 24), heading + "°   |   " + speed, label);
                if (helmHint.Length > 0)
                {
                    Fill(new Rect(340, 610, 600, 36), new Color(0.02f, 0.04f, 0.045f, 0.65f));
                    GUI.Label(new Rect(340, 610, 600, 36), helmHint, promptStyle);
                }
                Fill(new Rect(920, 24, 336, 78), new Color(0.02f, 0.04f, 0.045f, 0.65f));
                GUI.Label(new Rect(934, 30, 310, 70), tradeText, label);
                if (stormText.Length > 0)
                {
                    Fill(new Rect(24, 24, 400, 98), new Color(0.12f, 0.03f, 0.02f, 0.7f));
                    GUI.Label(new Rect(38, 30, 380, 90), stormText, label);
                }
                if (action.Length > 0) GUI.Label(new Rect(320, 424, 640, 40), action, promptStyle);
                if (board != null) Panel((board.Shipyard ? "ВЕРФЬ: " : "ДОСКА КОНТРАКТОВ: ") + TradeVoyage.Ports[board.Port], boardText, new Rect(330, 382, 620, 272));
                if (resultText.Length > 0) Panel("РЕЙС ЗАВЕРШЁН", resultText, new Rect(440, 110, 400, 270));
                if (prompt.Length > 0) GUI.Label(new Rect(320, 384, 640, 54), "Нажмите [E], чтобы " + prompt, promptStyle);
            }
            GUI.matrix = original;
        }
        private void Panel(string heading, string text, Rect area)
        {
            Fill(area, new Color(0.025f, 0.035f, 0.04f, 0.88f));
            GUI.Label(new Rect(area.x + 20, area.y + 14, area.width - 40, 34), heading, title);
            GUI.Label(new Rect(area.x + 20, area.y + 54, area.width - 40, area.height - 60), text, label);
        }
        private void DrawPause()
        {
            Fill(new Rect(0, 0, 1280, 720), new Color(0.025f, 0.035f, 0.04f, 0.96f));
            GUI.Label(new Rect(32, 30, 400, 42), "ПАУЗА", title);
            GUI.Label(new Rect(32, 82, 800, 28), player.Session.Active ? "Сетевая игра продолжается" : "Первый рейс", muted);
            GUI.Label(new Rect(32, 144, 360, 32), "Управление", title);
            GUI.Label(new Rect(32, 194, 365, 430),
                "WASD / стрелки   Движение\nМышь   Осмотреться\nSpace   Прыжок / грести вверх\nShift   Бег / нырять\nE / F   Взаимодействие, положить ящик\nЛКМ   Бросить ящик\nQ   Привязать / отвязать груз\nE удерживать   Помпа, заделать течь\n1–4 у доски   Контракты, верфь\nW / S   Подъём / спуск по трапу\nSpace на трапе   Сойти\nW / S у штурвала   Парус / задний ход\nA / D у штурвала   Руль\nB у штурвала   Якорь / швартовка\nE у штурвала   Отпустить\nTab   Камера от третьего лица\nV   Вид корабля\nR   Начать сначала (соло)\nESC   Закрыть меню", label);
            GUI.Label(new Rect(435, 144, 420, 32), "Настройки", title);
            GUI.Label(new Rect(435, 200, 420, 24), "Чувствительность мыши", label);
            player.Sensitivity = GUI.HorizontalSlider(new Rect(435, 238, 390, 20), player.Sensitivity, 0.04f, 0.3f);
            GUI.Label(new Rect(435, 282, 420, 24), "Качка камеры", label);
            player.CameraRock = GUI.HorizontalSlider(new Rect(435, 320, 390, 20), player.CameraRock, 0, 1);
            if (GUI.Button(new Rect(435, 370, 390, 42), lowQuality ? "Графика: низкая" : "Графика: обычная", button))
            {
                lowQuality = !lowQuality; Application.targetFrameRate = lowQuality ? 30 : 60;
                if (pipeline != null) { pipeline.renderScale = lowQuality ? 0.7f : originalScale; pipeline.shadowDistance = lowQuality ? 0 : originalShadows; }
            }
            if (GUI.Button(new Rect(435, 432, 390, 42), ship.SeaStrength < 1 ? "Море: спокойное" : "Море: сильная качка", button)) ship.SeaStrength = ship.SeaStrength < 1 ? 1.6f : 0.6f;
            if (!player.Session.Active || player.Session.IsHost)
            {
                bool confirming = Time.unscaledTime < confirmUntil;
                if (GUI.Button(new Rect(435, 494, 390, 42), confirming ? "Точно? Деньги и улучшения пропадут" : "Новая кампания", button))
                {
                    // Voyage numbers restart with the campaign, so the storm must forget the old ones too.
                    if (confirming) { trade.NewCampaign(); storm.ResetStorm(); }
                    confirmUntil = confirming ? 0 : Time.unscaledTime + 4;
                }
            }
            if (GUI.Button(new Rect(435, 620, 390, 48), "Продолжить", button)) player.SetPaused(false);
            player.Session.DrawLobbyGUI();
        }
        private void CreateStyles()
        {
            label = new GUIStyle(GUI.skin.label) { fontSize = 16, wordWrap = true }; label.normal.textColor = Color.white;
            title = new GUIStyle(label) { fontSize = 24, fontStyle = FontStyle.Bold };
            muted = new GUIStyle(label) { fontSize = 14 }; muted.normal.textColor = new Color(0.72f, 0.77f, 0.78f);
            promptStyle = new GUIStyle(label) { alignment = TextAnchor.MiddleCenter };
            button = new GUIStyle(GUI.skin.button) { fontSize = 16 };
        }
        private static void Fill(Rect rect, Color color)
        {
            Color original = GUI.color; GUI.color = color; GUI.DrawTexture(rect, Texture2D.whiteTexture); GUI.color = original;
        }
        private void OnDestroy()
        {
            if (pipeline != null) { pipeline.renderScale = originalScale; pipeline.shadowDistance = originalShadows; }
        }
    }
}
