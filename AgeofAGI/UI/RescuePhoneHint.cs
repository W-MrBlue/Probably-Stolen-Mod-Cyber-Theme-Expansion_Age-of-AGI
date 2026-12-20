using System.Collections;
using AgeOfAgi.Npcs.Stories;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AgeOfAgi.UI
{
    [HarmonyPatch(typeof(StoreShutterButton), nameof(StoreShutterButton.EndAndClose))]
    internal static class RescuePhoneHint
    {
        [HarmonyPostfix]
        private static void Postfix(StoreShutterButton __instance, float ___duration)
        {
            if (!MainlineContinuation.Enabled || !MainlinePhone.NeedsRescueCall(Mainline.Read(), Mainline.Day)) return;
            __instance.StartCoroutine(ShowAfterClose(___duration));
        }

        private static IEnumerator ShowAfterClose(float duration)
        {
            // EndAndClose starts the shutter animation before returning.
            yield return new WaitForSeconds(duration);
            var ui = PhoneUIManager.Instance;
            if (!MainlineContinuation.Enabled || ui == null || ui.phonePanel.activeSelf ||
                PlayerStore.Instance.storeState != PlayerStore.StoreState.CLOSED ||
                !MainlinePhone.NeedsRescueCall(Mainline.Read(), Mainline.Day)) yield break;

            var phone = Object.FindObjectOfType<StorePhoneObject>();
            if (phone == null) yield break;
            var canvas = phone.GetComponentInParent<Canvas>();
            if (canvas == null) yield break;
            var root = (RectTransform)canvas.rootCanvas.transform;
            var bubble = new GameObject("AgeOfAGI.RescueHint", typeof(RectTransform), typeof(Image));
            var panel = (RectTransform)bubble.transform;
            panel.SetParent(root, false);
            var background = bubble.GetComponent<Image>();
            background.raycastTarget = false;
            background.sprite = StoreUIManager.Instance.dialogBubbleList.GetSprite("defaultp");
            background.type = Image.Type.Sliced;

            var label = new GameObject("Message", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            label.rectTransform.SetParent(panel, false);
            label.raycastTarget = false;
            var template = DialogUIManager.Instance.clientBubble.textfield;
            label.font = template.font;
            label.color = template.color;
            label.fontSize = 24;
            label.alignment = TextAlignmentOptions.MidlineLeft;
            label.text = Mainline.Text("ml2_rescue_hint");
            float width = Mathf.Min(460, root.rect.width - 32);
            float height = label.GetPreferredValues(label.text, width - 48, Mathf.Infinity).y + 36;
            panel.sizeDelta = new Vector2(width, height);
            label.rectTransform.sizeDelta = new Vector2(width - 48, height - 24);

            var bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(root, phone.transform);
            var area = root.rect;
            float x = bounds.center.x < area.center.x ? bounds.max.x + 12 + width / 2 : bounds.min.x - 12 - width / 2;
            panel.localPosition = new Vector3(
                Mathf.Clamp(x, area.xMin + width / 2 + 8, area.xMax - width / 2 - 8),
                Mathf.Clamp(bounds.center.y, area.yMin + height / 2 + 8, area.yMax - height / 2 - 8), 0);

            float until = Time.unscaledTime + 15f;
            while (Time.unscaledTime < until && MainlineContinuation.Enabled && ui != null &&
                   !ui.phonePanel.activeSelf && PlayerStore.Instance.storeState == PlayerStore.StoreState.CLOSED)
                yield return null;
            Object.Destroy(bubble);
        }
    }
}
