using TMPro;
using UnityEngine;
using UnityEngine.UI;
using WelpTimeToDie.RectanglePrototype;

namespace WelpTimeToDie.LevelFlow
{
    public sealed partial class SceneNavigator
    {
        [SerializeField] GameObject loreHero, loreGoblin, loreGolem, loreTrap, loreBoss;
        enum Chapter { Story, Enemies, Heroes }
        static readonly string[] Chapters = { "The Story", "Enemies", "Playable Characters" };
        static readonly string[] Monsters = { "Goblins", "Golems", "Gundam", "The Bad Wizard" };
        static readonly string[] Heroes = { "The Barbarian", "The Wizard", "The Rogue" };
        static readonly FighterClass[] Classes = { FighterClass.Barbarian, FighterClass.Wizard, FighterClass.Rogue };
        static readonly Color32 Wine = new Color32(118, 43, 65, 255);
        static readonly Color32 Ochre = new Color32(184, 116, 65, 255);
        RectTransform book, spread;
        string[] paragraphs;

        void OpenBook()
        {
            paragraphs = Resources.Load<TextAsset>("Lore").text.Replace("\r", "").Trim()
                .Split(new[] { "\n\n" }, System.StringSplitOptions.RemoveEmptyEntries);
            book = Node("Lore book", overlay, 0, 0, 1120, 550);
            Paint(book, Wine);
            Paint(Node("Gilt edges", book, 0, 0, 1104, 534), Gold);
            Paint(Node("Binding", book, 0, 0, 1096, 526), Ochre);
            Option(book, "Close book", 0, -312, 240, Back);
            TurnTo(Chapter.Story);
        }

        RectTransform Leaf(int side, int number)
        {
            var leaf = Node(side < 0 ? "Left page" : "Right page", spread, side * 274, 2, 538, 516);
            Paint(leaf, side < 0 ? new Color32(248, 220, 166, 255) : new Color32(255, 234, 189, 255));
            Paint(Node("Fold", leaf, -side * 264, 0, 10, 516), new Color32(156, 85, 53, 55));
            foreach (int sign in new[] { -1, 1 })
            {
                Paint(Node("Rule", leaf, 0, sign * 232, 466, 2), Ochre);
                foreach (int end in new[] { -1, 1 })
                    Paint(Node("Corner", leaf, end * 233, sign * 232, 8, 8), Wine);
            }
            Print(leaf, number.ToString(), -245, 22, 16, true);
            return leaf;
        }

        void Print(RectTransform leaf, string value, float y, float height, float size, bool heading = false)
        {
            var rect = Node(heading ? "Title" : "Passage", leaf, 0, y, 460, height);
            var text = rect.gameObject.AddComponent<TextMeshProUGUI>();
            text.font = menuFont;
            text.color = heading ? Wine : Ink;
            text.fontSizeMax = size;
            text.fontSizeMin = 14;
            text.enableAutoSizing = true;
            text.alignment = heading ? TextAlignmentOptions.Center : TextAlignmentOptions.TopLeft;
            text.raycastTarget = false;
            text.text = value;
        }

        void TurnTo(Chapter chapter, int index = 0)
        {
            if (spread != null)
            {
                spread.gameObject.SetActive(false);
                Destroy(spread.gameObject);
            }
            spread = Node("Pages", book, 0, 0, 1100, 530);
            Button focus = null;
            for (int i = 0; i < Chapters.Length; i++)
            {
                var tab = (Chapter)i;
                var button = Option(spread, Chapters[i], (i - 1) * 290, 312, 274, () => TurnTo(tab), chapter == tab);
                if (chapter == tab) focus = button;
            }
            int pageNumber = chapter == Chapter.Story ? 1 : (chapter == Chapter.Enemies ? 3 : 11) + index * 2;
            var left = Leaf(-1, pageNumber);
            var right = Leaf(1, pageNumber + 1);
            if (chapter == Chapter.Story)
            {
                Print(left, "How did we get here?", 192, 60, 34, true);
                Print(left, paragraphs[0] + "\n\n" + paragraphs[1], -34, 378, 21);
                Print(right, paragraphs[2], 102, 205, 21);
                Paint(Node("Divider", right, 0, -12, 140, 3), Ochre);
                Print(right, paragraphs[3], -126, 192, 21);
                focus.Select();
                return;
            }

            bool heroes = chapter == Chapter.Heroes;
            string[] entries = heroes ? Heroes : Monsters;
            Print(left, Chapters[(int)chapter], 194, 54, 32, true);
            if (heroes) Print(left, paragraphs[8], 62, 204, 19);
            for (int i = 0; i < entries.Length; i++)
            {
                int entry = i;
                var button = Option(left, entries[i], 0, heroes ? -78 - i * 58 : 90 - i * 80, 390,
                    () => TurnTo(chapter, entry), i == index);
                if (i == index) focus = button;
            }
            Print(right, entries[index], 197, 50, 31, true);
            Paint(Node("Portrait frame", right, 0, 80, 254, 162), Ochre);
            var portrait = Node("Portrait", right, 0, 80, 246, 154);
            portrait.gameObject.AddComponent<RawImage>().raycastTarget = false;
            var model = heroes ? loreHero : index switch
            {
                0 => loreGoblin, 1 => loreGolem, 2 => loreTrap, _ => loreBoss
            };
            portrait.gameObject.AddComponent<LorePortrait>().Show(model,
                heroes ? Classes[index] : (FighterClass?)null, !heroes && index == 0, !heroes && index == 1);
            Print(right, paragraphs[(heroes ? 9 : 4) + index], -118, 206, 20);
            focus.Select();
        }
    }
}
