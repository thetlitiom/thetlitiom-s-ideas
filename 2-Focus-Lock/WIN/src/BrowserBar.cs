using System;
using System.Windows.Automation;

namespace FocusLock
{
    internal sealed class BrowserBar
    {
        private static readonly string[] Labels = {
            "地址和搜索栏", "地址栏和搜索栏", "地址栏与搜索栏", "地址列和搜尋列", "網址列和搜尋列",
            "地址栏", "网址栏", "地址栏和搜索框", "搜索或输入 Web 地址", "搜索或输入网址",
            "Address and search bar", "Address bar", "Search or enter web address",
            "Search with Google or enter address", "Search or enter address", "Search or enter URL"
        };

        private static Condition EditCondition()
        {
            var choices = new System.Collections.Generic.List<Condition>();
            foreach (string label in Labels)
                choices.Add(new PropertyCondition(AutomationElement.NameProperty, label, PropertyConditionFlags.IgnoreCase));
            foreach (string id in new[] { "addressEditBox", "urlbar-input", "urlbar", "omnibox" })
                choices.Add(new PropertyCondition(AutomationElement.AutomationIdProperty, id));
            choices.Add(new PropertyCondition(AutomationElement.ClassNameProperty, "OmniboxViewViews"));
            return new AndCondition(new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Edit),
                new OrCondition(choices.ToArray()));
        }

        private static readonly Condition Address = EditCondition();
        private readonly AutomationElement root, edit;
        private readonly ValuePattern value;

        private BrowserBar(AutomationElement root, AutomationElement edit, ValuePattern value)
        {
            this.root = root; this.edit = edit; this.value = value;
        }

        // Reject webpage fields, even if they have the same label as the real address bar.
        private static bool InBrowserUi(AutomationElement root, AutomationElement element)
        {
            var walker = TreeWalker.RawViewWalker;
            for (int depth = 0; depth < 32 && element != null; ++depth)
            {
                if (Automation.Compare(root, element)) return true;
                if (element.Current.ControlType == ControlType.Document ||
                    element.Current.ClassName == "Chrome_RenderWidgetHostHWND") return false;
                element = walker.GetParent(element);
            }
            return false;
        }

        internal static BrowserBar Find(IntPtr h)
        {
            var root = AutomationElement.FromHandle(h);
            var edit = root.FindFirst(TreeScope.Descendants, Address);
            object pattern;
            if (edit == null || edit.Current.IsPassword || !InBrowserUi(root, edit) ||
                !edit.TryGetCurrentPattern(ValuePattern.Pattern, out pattern)) return null;
            return new BrowserBar(root, edit, (ValuePattern)pattern);
        }

        internal bool Matches()
        {
            return !edit.Current.IsOffscreen && edit.Current.IsEnabled && !edit.Current.HasKeyboardFocus
                && Rules.IsHomepage(value.Current.Value);
        }

        private static readonly Condition SelectedTab = new AndCondition(
            new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.TabItem),
            new PropertyCondition(SelectionItemPattern.IsSelectedProperty, true));

        internal bool Close(Func<bool> stillActive, Func<bool> shortcut)
        {
            if (!stillActive() || !Matches()) return false;
            var tab = root.FindFirst(TreeScope.Descendants, SelectedTab);
            if (tab != null && InBrowserUi(root, tab))
            {
                object selection;
                if (tab.TryGetCurrentPattern(SelectionItemPattern.Pattern, out selection))
                {
                    var item = (SelectionItemPattern)selection;
                    var container = item.Current.SelectionContainer;
                    object group;
                    if (container != null && container.TryGetCurrentPattern(SelectionPattern.Pattern, out group)
                        && ((SelectionPattern)group).Current.GetSelection().Length > 1) return false;
                    // Prefer the tab's own button, keeping the action tied to this tab.
                    foreach (AutomationElement button in tab.FindAll(TreeScope.Descendants,
                        new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button)))
                    {
                        string name = button.Current.Name;
                        if (!name.StartsWith("关闭标签") && !name.StartsWith("关闭选项卡") &&
                            !name.StartsWith("Close tab", StringComparison.OrdinalIgnoreCase) &&
                            !name.StartsWith("關閉分頁") && name != "关闭" && name != "Close") continue;
                        object invoke;
                        if (!button.TryGetCurrentPattern(InvokePattern.Pattern, out invoke)) continue;
                        if (!item.Current.IsSelected || !Matches() || !stillActive()) return false;
                        ((InvokePattern)invoke).Invoke();
                        return true;
                    }
                    if (!item.Current.IsSelected) return false;
                }
            }
            // Some providers expose no tab buttons. Recheck the address before Ctrl+W.
            return Matches() && stillActive() && shortcut();
        }
    }
}
