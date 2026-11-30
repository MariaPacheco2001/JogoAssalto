using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace GolpeCalculado
{
    // Janela dos minijogos (fusível do terminal e cabo das câmaras), por cima do jogo.
    // A moldura (fundo, título, "Esc fechar", barra do tempo parado, área do conteúdo e instrução) está no Canvas,
    // em Interface > Minijogo. O conteúdo de cada caixa é criado aqui quando a janela abre e apagado quando fecha.
    // Cada ação dá a mudança na janela; o som e a frase da barra de mensagens vêm do HeistGame.
    public sealed class MinigameWindow : MonoBehaviour
    {
        [Header("Moldura (no Canvas)")]
        public Text title;
        [Tooltip("Linha do objetivo, sempre visível no topo da janela.")] public Text objective;
        public Text hint;
        public GameObject bar;
        public Image barFill;
        public Text barText;
        [Tooltip("Área do conteúdo (pivot ao centro). Os cabos, o encaixe e o fusível são criados aqui.")] public RectTransform content;
        public Font font;

        [Header("Cores")]
        public Color frozenColor = new Color(.95f, .69f, .28f);
        public Color runningColor = new Color(.92f, .36f, .30f);
        public Color textColor = new Color(.88f, .90f, .90f);
        public Color metalColor = new Color(.55f, .57f, .58f);
        public Color okColor = new Color(.35f, .85f, .45f);

        HeistGame game;
        HeistItem item;
        bool hard;

        // Fusível
        RectTransform slot, card;
        Image cardImage, lamp, flash;
        Text slotText, cardText;
        Outline cardOutline, slotOutline;
        Vector2 cardHome;

        // Cabos
        CableLayout layout;
        CableWire[] wires;
        Image[] ends, labels;
        Image cameraLamp, lightsLamp;
        static readonly Color LabelColor = new Color(.20f, .22f, .23f), LabelLit = new Color(.42f, .45f, .47f), CutEnd = new Color(.16f, .16f, .16f);

        // Peças criadas, para os testes.
        public RectTransform Slot => slot;
        public RectTransform Card => card;
        public CableWire[] Wires => wires;
        public Image[] Labels => labels;
        public Image[] Ends => ends;
        public Image CameraLamp => cameraLamp;
        public Image LightsLamp => lightsLamp;

        public void Open(HeistGame game, HeistGame.Minigame kind, HeistItem item)
        {
            this.game = game;
            this.item = item;
            hard = game.Level == HeistGame.Difficulty.Hard;
            gameObject.SetActive(true);
            Clear();
            if (kind == HeistGame.Minigame.Fuse)
                BuildFuse();
            else
                BuildCables();
        }

        public void Hide()
        {
            Clear();
            gameObject.SetActive(false);
        }

        void Clear()
        {
            StopAllCoroutines();
            for (int i = content.childCount - 1; i >= 0; i--)
            {
                var child = content.GetChild(i).gameObject;
                child.SetActive(false);
                Destroy(child);
            }
            layout = null;
            intro = null;
            wires = null;
            ends = labels = null;
            slot = card = null;
        }

        // Barra do topo: no Normal mostra o tempo de mundo parado que resta nesta caixa; no Difícil avisa que o mundo não pára.
        public void RefreshBar(bool normal, float left, float total)
        {
            bar.SetActive(true);
            // A barra encolhe pela largura (uma Image sem sprite não respeita o modo Filled).
            float fraction = normal && left > 0 ? left / total : 0;
            var fill = barFill.rectTransform;
            fill.anchorMin = Vector2.zero;
            fill.anchorMax = new Vector2(fraction, 1);
            fill.offsetMin = fill.offsetMax = Vector2.zero;
            if (normal && left > 0)
            {
                barFill.fillAmount = fraction;
                barFill.color = frozenColor;
                barText.text = "Mundo parado · " + Mathf.CeilToInt(left) + " s";
                barText.color = frozenColor;
            }
            else
            {
                barFill.fillAmount = 0;
                barText.text = normal ? "O mundo voltou a correr" : "O mundo não para";
                barText.color = runningColor;
            }
        }

        // ---------- Peças da interface ----------

        Image Box(string name, Transform parent, Vector2 position, Vector2 size, Color color, bool raycast = false)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            var image = go.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = raycast;
            return image;
        }

        Text Label(string name, Transform parent, Vector2 position, Vector2 size, string text, int fontSize, Color color, FontStyle style = FontStyle.Normal)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            var label = go.GetComponent<Text>();
            label.font = font;
            label.text = text;
            label.fontSize = fontSize;
            label.fontStyle = style;
            label.color = color;
            label.alignment = TextAnchor.MiddleCenter;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.raycastTarget = false;
            return label;
        }

        Camera EventCamera
        {
            get
            {
                var canvas = GetComponentInParent<Canvas>();
                return canvas == null || canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            }
        }

        IEnumerator Flash(Image image, Color color, float duration)
        {
            for (float t = 0; t < duration; t += Time.unscaledDeltaTime)
            {
                if (image == null)
                    yield break;
                image.color = new Color(color.r, color.g, color.b, color.a * (1 - t / duration));
                yield return null;
            }
            if (image != null)
                image.color = Color.clear;
        }

        // ---------- Fusível ----------

        void BuildFuse()
        {
            title.text = "Caixa de alimentação — Terminal do arquivo";
            if (objective != null)
                objective.text = "Objetivo: alimentar o terminal do arquivo.";
            hint.text = "Arrasta o fusível para o encaixe.";
            Rect r = content.rect;
            float left = -r.width * .22f, right = r.width * .22f;

            Label("Título do encaixe", content, new Vector2(left, r.yMax - 14), new Vector2(320, 26), "ENCAIXE DO TERMINAL", 18, textColor, FontStyle.Bold);
            lamp = Box("Luz do encaixe", content, new Vector2(left, r.yMax - 38), new Vector2(22, 22), new Color(.25f, .25f, .25f));
            var slotImage = Box("Encaixe", content, new Vector2(left, -14), new Vector2(190, 230), new Color(.16f, .18f, .19f));
            slot = slotImage.rectTransform;
            slotOutline = slotImage.gameObject.AddComponent<Outline>();
            slotOutline.effectDistance = new Vector2(4, -4);
            slotOutline.effectColor = new Color(1, 1, 1, .12f);
            Box("Fundo do encaixe", slot, new Vector2(0, -4), new Vector2(104, 168), new Color(.07f, .08f, .08f));
            Box("Contacto de cima", slot, new Vector2(0, 74), new Vector2(64, 10), metalColor);
            Box("Contacto de baixo", slot, new Vector2(0, -82), new Vector2(64, 10), metalColor);
            slotText = Label("Estado do encaixe", content, new Vector2(left, r.yMin + 14), new Vector2(360, 26), "ENCAIXE VAZIO", 17, textColor);

            string held = game.HeldFuse;
            Label("Título do fusível", content, new Vector2(right, r.yMax - 14), new Vector2(320, 26), "O TEU FUSÍVEL", 18, textColor, FontStyle.Bold);
            cardImage = Box("Fusível", content, new Vector2(right, -14), new Vector2(84, 150), new Color(.86f, .82f, .72f), true);
            card = cardImage.rectTransform;
            cardHome = card.anchoredPosition;
            Box("Tampa de cima", card, new Vector2(0, 62), new Vector2(84, 26), metalColor);
            Box("Tampa de baixo", card, new Vector2(0, -62), new Vector2(84, 26), metalColor);
            cardText = Label("Amperes", card, Vector2.zero, new Vector2(84, 60), (held != null ? HeistGame.FuseAmps(held) : 0) + " A", 30, new Color(.15f, .15f, .15f), FontStyle.Bold);
            cardOutline = cardImage.gameObject.AddComponent<Outline>();
            cardOutline.effectDistance = new Vector2(4, -4);
            cardOutline.effectColor = Color.clear;
            card.gameObject.AddComponent<FuseCard>().window = this;
            flash = Box("Clarão", content, Vector2.zero, r.size, Color.clear);
        }

        public void HoverFuse(bool on)
        {
            if (card == null || game.MinigameResult)
                return;
            cardOutline.effectColor = on ? Color.white : Color.clear;
            card.localScale = Vector3.one * (on ? 1.06f : 1);
        }

        // Arrastar o fusível: segue o rato, o encaixe realça quando o fusível está por cima e, ao largar lá, instala-o.
        public void DragFuse(Vector2 screen, bool released)
        {
            if (card == null || game.MinigameResult)
                return;
            var camera = EventCamera;
            bool over = RectTransformUtility.RectangleContainsScreenPoint(slot, screen, camera);
            if (!released)
            {
                if (RectTransformUtility.ScreenPointToLocalPointInRectangle(content, screen, camera, out var local))
                    card.anchoredPosition = local;
                slotOutline.effectColor = over ? frozenColor : new Color(1, 1, 1, .12f);
                return;
            }
            slotOutline.effectColor = new Color(1, 1, 1, .12f);
            if (!over || !game.InsertFuse())
                card.anchoredPosition = cardHome;
        }

        public void ShowFuseResult(bool installed)
        {
            if (card == null)
                return;
            card.anchoredPosition = slot.anchoredPosition + new Vector2(0, -4);
            card.localScale = Vector3.one;
            cardOutline.effectColor = Color.clear;
            if (installed)
            {
                lamp.color = okColor;
                slotText.text = "LIGADO · TERMINAL COM ENERGIA";
                slotText.color = okColor;
            }
            else
            {
                cardImage.color = new Color(.12f, .10f, .09f);
                cardText.text = "X";
                cardText.color = new Color(1, .55f, .2f);
                lamp.color = runningColor;
                slotText.text = "FUSÍVEL QUEIMADO";
                slotText.color = runningColor;
                StartCoroutine(Flash(flash, new Color(1, .62f, .2f, .85f), .6f));
            }
        }

        // ---------- Cabos ----------

        float CableX(int i) => -(content.rect.width - 120) * .5f + (i + .5f) * (content.rect.width - 120) / layout.labels.Length;

        void BuildCables()
        {
            layout = game.Cables(item);
            int n = layout.labels.Length;
            title.text = "Caixa de junção — Câmara " + HeistGame.CameraTitle(item.circuit);
            if (objective != null)
                objective.text = "Objetivo: cortar o cabo da câmara " + HeistGame.CameraName(item.circuit) + " sem apagar as luzes.";
            // Passar o rato só mostra; só o clique corta.
            hint.text = hard
                ? "Segue o cabo com os olhos. Clica numa ponta para a cortar."
                : "Passa o rato numa ponta para ver o cabo. Clica para o cortar.";
            Rect r = content.rect;
            float labelY = r.yMax - 50, endY = r.yMin + 24;
            float labelWidth = Mathf.Min(116, (r.width - 120) / n - 12);

            // Luzes de estado (só no Normal): a câmara (vermelha, acesa) e as luzes da zona (amarelas).
            cameraLamp = lightsLamp = null;
            if (!hard)
            {
                cameraLamp = Box("Luz da câmara", content, new Vector2(r.xMax - 200, r.yMax - 10), new Vector2(16, 16), new Color(.95f, .2f, .18f));
                Label("Texto da câmara", content, new Vector2(r.xMax - 150, r.yMax - 10), new Vector2(80, 20), "CÂMARA", 14, textColor);
                lightsLamp = Box("Luz das luzes", content, new Vector2(r.xMax - 90, r.yMax - 10), new Vector2(16, 16), new Color(1, .85f, .35f));
                Label("Texto das luzes", content, new Vector2(r.xMax - 48, r.yMax - 10), new Vector2(70, 20), "LUZES", 14, textColor);
            }

            labels = new Image[n];
            for (int i = 0; i < n; i++)
            {
                labels[i] = Box("Etiqueta " + (i + 1), content, new Vector2(CableX(i), labelY), new Vector2(labelWidth, 32), LabelColor);
                if (layout.worn[i])
                {
                    // Etiqueta riscada: não se lê o que lá estava.
                    Label("Texto", labels[i].transform, Vector2.zero, new Vector2(labelWidth, 32), "· · · ·", 18, new Color(.6f, .6f, .6f));
                    var scratch = Box("Risco", labels[i].transform, Vector2.zero, new Vector2(labelWidth * .9f, 4), new Color(.55f, .12f, .1f));
                    scratch.rectTransform.localRotation = Quaternion.Euler(0, 0, 14);
                    var scratch2 = Box("Risco 2", labels[i].transform, Vector2.zero, new Vector2(labelWidth * .8f, 3), new Color(.55f, .12f, .1f));
                    scratch2.rectTransform.localRotation = Quaternion.Euler(0, 0, -10);
                }
                else
                {
                    Label("Texto", labels[i].transform, Vector2.zero, new Vector2(labelWidth, 32), layout.labels[i], 17, textColor, FontStyle.Bold);
                }
            }

            wires = new CableWire[n];
            for (int i = 0; i < n; i++)
            {
                // Sem CanvasRenderer o cabo não é desenhado (era o que acontecia: só se viam as etiquetas e as pontas).
                var go = new GameObject("Cabo " + (i + 1), typeof(RectTransform), typeof(CanvasRenderer), typeof(CableWire));
                go.transform.SetParent(content, false);
                var rect = (RectTransform)go.transform;
                // O cabo ocupa a área toda do conteúdo (com um retângulo de tamanho zero o Canvas não o desenhava).
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.pivot = new Vector2(.5f, .5f);
                rect.offsetMin = rect.offsetMax = Vector2.zero;
                var wire = go.GetComponent<CableWire>();
                wire.from = new Vector2(CableX(i), labelY - 16);
                wire.to = new Vector2(CableX(layout.bottom[i]), endY + 14);
                wire.width = 7;
                wire.color = layout.colors[i];
                wire.raycastTarget = false;
                wire.SetVerticesDirty();
                wires[i] = wire;
            }

            ends = new Image[n];
            for (int j = 0; j < n; j++)
            {
                ends[j] = Box("Ponta " + (j + 1), content, new Vector2(CableX(j), endY), new Vector2(40, 30), metalColor, true);
                Box("Cobre", ends[j].transform, new Vector2(0, -10), new Vector2(12, 8), new Color(.8f, .5f, .25f));
                var end = ends[j].gameObject.AddComponent<CableEnd>();
                end.window = this;
                end.index = j;
            }

            // Um cabo errado já cortado (luzes ainda apagadas) aparece cortado e não se pode voltar a cortar.
            int wrong = game.WrongCut(item);
            if (wrong >= 0)
            {
                wires[wrong].SetCut(true);
                ends[layout.bottom[wrong]].color = CutEnd;
                if (lightsLamp != null)
                    lightsLamp.color = CutEnd;
            }
        }

        // Normal: o cabo inteiro realça até à etiqueta. Difícil: só a ponta onde está o rato.
        public void HoverEnd(int end, bool on)
        {
            if (layout == null || game.MinigameResult)
                return;
            int top = layout.CableAtEnd(end);
            bool cut = top == game.WrongCut(item);
            ends[end].color = cut ? CutEnd : on ? Color.white : metalColor;
            if (hard || cut)
                return;
            var wire = wires[top];
            wire.color = on ? Color.Lerp(layout.colors[top], Color.white, .45f) : layout.colors[top];
            wire.width = on ? 12 : 7;
            wire.SetVerticesDirty();
            if (on)
                wire.transform.SetSiblingIndex(ends[0].transform.GetSiblingIndex() - 1);
            labels[top].color = on ? LabelLit : LabelColor;
        }

        // ---------- Cartão da primeira vez ----------

        GameObject intro;
        public GameObject Intro => intro;

        // Cartão curto por cima do conteúdo, na primeira vez que se abre cada tipo de caixa. Fecha com um clique.
        public void ShowIntro(string text)
        {
            if (intro != null)
                Destroy(intro);
            intro = null;
            if (string.IsNullOrEmpty(text))
                return;
            Rect r = content.rect;
            var cover = Box("Cartão da primeira vez", content, Vector2.zero, r.size, new Color(.05f, .06f, .07f, .88f), true);
            intro = cover.gameObject;
            var card = Box("Cartão", cover.transform, Vector2.zero, new Vector2(Mathf.Min(560, r.width - 40), 170), new Color(.16f, .18f, .19f));
            var outline = card.gameObject.AddComponent<Outline>();
            outline.effectColor = frozenColor;
            outline.effectDistance = new Vector2(2, -2);
            Label("Texto", card.transform, new Vector2(0, 18), new Vector2(card.rectTransform.sizeDelta.x - 40, 110), text, 17, textColor);
            Label("Continuar", card.transform, new Vector2(0, -62), new Vector2(300, 24), "Clica para continuar", 15, frozenColor, FontStyle.Bold);
            var button = cover.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.onClick.AddListener(() => game.DismissIntro());
        }

        public void HideIntro()
        {
            if (intro != null)
            {
                intro.SetActive(false);
                Destroy(intro);
            }
            intro = null;
        }

        public void ClickEnd(int end)
        {
            if (layout != null)
                game.CutCable(end);
        }

        public void ShowCableResult(int end, bool camera)
        {
            if (layout == null)
                return;
            int top = layout.CableAtEnd(end);
            var wire = wires[top];
            wire.color = layout.colors[top];
            wire.width = 7;
            wire.SetCut(true);
            ends[end].color = CutEnd;
            labels[top].color = LabelColor;
            var spark = Box("Faísca", content, wire.Point(.84f), new Vector2(30, 30), Color.clear);
            StartCoroutine(Flash(spark, new Color(1, .92f, .45f, 1), .5f));
            var lamp = camera ? cameraLamp : lightsLamp;
            if (lamp != null)
                lamp.color = CutEnd;
        }
    }
}
