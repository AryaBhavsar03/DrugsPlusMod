using System.Collections.Generic;
using System.Linq;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Il2CppScheduleOne.Dialogue;
using Il2CppScheduleOne.Money;
using Il2CppScheduleOne.Property;
using Il2CppTMPro;
using MelonLoader;
using UnityEngine;
using Object = UnityEngine.Object;

namespace MapPlus.Region
{
    /// <summary>
    /// Ray (the game's estate agent) sells the Estate and the Casino the game's way. His conversation
    /// (<see cref="ConversationName"/>) lists properties and businesses as choices labelled with their codes; picking
    /// one leads to his confirm node, and his dialogue handler finds the property by that label among the unowned
    /// ones, shows its name and price, checks the online balance and, on yes, pays and transfers it. So each of ours
    /// is one more choice on his list (before "Nevermind"), linked to the same confirm node.
    ///
    /// His office's whiteboards carry a listing poster per property (photo, name, price, loading docks, employees),
    /// which the game hides once it is owned: ours are copies of the Barn's and the Laundromat's, in the next free
    /// place on each board, with a photo rendered once the game's camera is up.
    /// </summary>
    internal static class Realtor
    {
        public const string ConversationName = "Realtor_SellProperty";

        public static Transform EstatePoster { get; private set; }
        public static Transform CasinoPoster { get; private set; }
        private static bool _photos;

        public static void Build(MelonLogger.Instance log)
        {
            _photos = false;
            var added = new List<string>();
            foreach (var conversation in Resources.FindObjectsOfTypeAll<Conversation>())
            {
                if (conversation.name != ConversationName)
                    continue;
                if (EstateProperty.Property != null && AddChoice(conversation, "PROPERTY_CHOICE", "CONFIRM", EstateProperty.Code, "The Shore Drive Estate (<PRICE>)"))
                    added.Add(EstateProperty.Name);
                if (CasinoBusiness.Business != null && AddChoice(conversation, "BUSINESS_CHOICE", "CONFIRM_BUSINESS", CasinoBusiness.Code, "The Casino (<PRICE>)"))
                    added.Add(CasinoBusiness.Name);
            }
            log.Msg(added.Count > 0 ? $"Ray now sells: {string.Join(", ", added)}." : "Ray's lists already had ours (or the conversation was not found).");

            EstatePoster = Poster(EstateProperty.Property, "barn", EstateProperty.DockKerbs.Length.ToString(), EstateProperty.EmployeeCapacity.ToString());
            CasinoPoster = Poster(CasinoBusiness.Business, "laundromat", null, null);
        }

        public static void Reset()
        {
            EstatePoster = null;
            CasinoPoster = null;
            _photos = false;
        }

        /// <summary>Once the game's camera is up: the posters' photos.</summary>
        public static void Tick(MelonLogger.Instance log)
        {
            if (_photos || Camera.main == null)
                return;
            _photos = true;
            var g = Layout.GroundY;
            Photo(EstatePoster, new Vector3(81f, g + 8f, 162f), new Vector3(81f, g + 5f, 193f), "Listing_ShoreDriveEstate");
            Photo(CasinoPoster, new Vector3(32.5f, 5.5f, 79f), new Vector3(19.5f, 3.8f, 90f), "Listing_Casino");
            log.Msg("Listing posters: photos taken.");
        }

        /// <summary>One more choice on Ray's list, before its last ("Nevermind"), leading to the confirm node.</summary>
        private static bool AddChoice(Conversation conversation, string listLabel, string confirmLabel, string code, string text)
        {
            var list = conversation.GetDialogueNodeByLabel(listLabel);
            var confirm = conversation.GetDialogueNodeByLabel(confirmLabel);
            if (list == null || confirm == null || list.choices == null || list.choices.Length == 0)
                return false;
            var old = list.choices.ToArray();
            if (old.Any(c => c.ChoiceLabel == code))
                return false;
            var sample = old.LastOrDefault(c => !string.IsNullOrEmpty(c.ChoiceLabel)) ?? old[0];
            var choice = sample.GetCopy();
            choice.Guid = PropertyKit.Guid("realtor/" + code);
            choice.ChoiceLabel = code;
            choice.ChoiceText = text;
            var at = System.Array.IndexOf(old, sample) + 1;
            var choices = new List<DialogueChoiceData>(old);
            choices.Insert(at, choice);
            list.choices = new Il2CppReferenceArray<DialogueChoiceData>(choices.ToArray());
            conversation.NodeLinks.Add(new NodeLinkData
            {
                BaseDialogueOrBranchNodeGuid = list.Guid,
                BaseChoiceOrOptionGUID = choice.Guid,
                TargetNodeGuid = confirm.Guid,
            });
            return true;
        }

        /// <summary>A copy of a listing poster of the game's on the same board, in the next free place, for <paramref name="property"/>.</summary>
        private static Transform Poster(Property property, string sampleCode, string docks, string employees)
        {
            var sample = PropertyKit.Find(sampleCode)?.ListingPoster;
            if (property == null || sample == null)
                return null;
            var board = sample.parent;
            var poster = Object.Instantiate(sample.gameObject, board, false).transform;
            poster.name = "PropertyListing " + property.PropertyName;
            poster.position = FreeSlot(board, poster);
            PropertyKit.SetText(poster, "Title", property.PropertyName);
            PropertyKit.SetText(poster, "Price", MoneyManager.FormatAmount(property.Price, false, false));
            if (docks != null)
                Text(poster, "Parking/Text", docks);
            if (employees != null)
                Text(poster, "Employee/Text", employees);
            poster.gameObject.SetActive(!property.IsOwned);
            property.ListingPoster = poster;
            return poster;
        }

        private static void Text(Transform poster, string path, string text)
        {
            var tmp = poster.Find(path)?.GetComponent<TMP_Text>();
            if (tmp != null)
                tmp.text = text;
        }

        /// <summary>
        /// The game's posters stand in rows on a board (three on the bottom row, two on the top, the boards are no
        /// wider): ours takes the next place in the first row from the top with fewer than the fullest row, that row
        /// lined up with the fullest one (so the top row's two move to its first two places), else a row below.
        /// </summary>
        private static Vector3 FreeSlot(Transform board, Transform ours)
        {
            var posters = new List<Transform>();
            for (var i = 0; i < board.childCount; i++)
            {
                var c = board.GetChild(i);
                if (c != ours && c.name.StartsWith("PropertyListing"))
                    posters.Add(c);
            }
            var rows = posters.GroupBy(t => Mathf.Round(t.position.y * 10f)).OrderByDescending(g => g.Key).Select(g => g.OrderBy(t => t.position.x).ToList()).ToList();
            var places = rows.OrderByDescending(r => r.Count).First().Select(t => t.position.x).ToList();
            foreach (var row in rows)
            {
                if (row.Count >= places.Count)
                    continue;
                for (var i = 0; i < row.Count; i++)
                    row[i].position = new Vector3(places[i], row[i].position.y, row[i].position.z);
                return new Vector3(places[row.Count], row[0].position.y, row[0].position.z);
            }
            var lowest = rows.Last()[0].position;
            return new Vector3(places[0], lowest.y - 0.5f, lowest.z);
        }

        private static void Photo(Transform poster, Vector3 from, Vector3 to, string name)
        {
            var image = poster?.Find("Image")?.GetComponent<SpriteRenderer>();
            var main = Camera.main;
            if (image == null || image.sprite == null || main == null)
                return;
            var old = image.sprite;
            var w = Mathf.RoundToInt(old.rect.width);
            var h = Mathf.RoundToInt(old.rect.height);
            var go = new GameObject("MapPlus Listing Camera");
            var rt = RenderTexture.GetTemporary(w, h, 24, RenderTextureFormat.ARGB32);
            var fog = RenderSettings.fog;
            try
            {
                var cam = go.AddComponent<Camera>();
                cam.CopyFrom(main);
                cam.enabled = false;
                cam.fieldOfView = 50f;
                cam.farClipPlane = 1000f;
                cam.targetTexture = rt;
                go.transform.position = from;
                go.transform.LookAt(to);
                RenderSettings.fog = false;
                cam.Render();
                var previous = RenderTexture.active;
                RenderTexture.active = rt;
                var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = name };
                tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                tex.Apply(false, false);
                RenderTexture.active = previous;
                var sprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(old.pivot.x / old.rect.width, old.pivot.y / old.rect.height), old.pixelsPerUnit);
                sprite.name = name;
                image.sprite = sprite;
            }
            finally
            {
                RenderSettings.fog = fog;
                RenderTexture.ReleaseTemporary(rt);
                Object.Destroy(go);
            }
        }
    }
}
