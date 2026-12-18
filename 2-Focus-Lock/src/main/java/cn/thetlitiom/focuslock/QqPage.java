package cn.thetlitiom.focuslock;

import android.graphics.Rect;
import android.view.accessibility.AccessibilityNodeInfo;
import java.util.List;

final class QqPage {
    private static boolean label(AccessibilityNodeInfo n) {
        return Rules.targetLabel(n.getText()) || Rules.targetLabel(n.getContentDescription());
    }

    static boolean clickedLabel(AccessibilityNodeInfo source) {
        if (source == null) return false;
        try {
            if (label(source)) return true;
            // A clicked tab container may carry its text on a child.
            if (source.getChildCount() > 4) return false;
            for (int i = 0; i < source.getChildCount(); i++) {
                AccessibilityNodeInfo child = source.getChild(i);
                if (child == null) continue;
                try {
                    if (label(child)) return true;
                } finally { child.recycle(); }
            }
            return false;
        } finally { source.recycle(); }
    }

    private static boolean visibleLabel(AccessibilityNodeInfo root, String text) {
        List<AccessibilityNodeInfo> nodes = root.findAccessibilityNodeInfosByText(text);
        boolean found = false;
        for (AccessibilityNodeInfo node : nodes) {
            if (node.isVisibleToUser() && (text.contentEquals(String.valueOf(node.getText()))
                    || text.contentEquals(String.valueOf(node.getContentDescription())))) found = true;
            node.recycle();
        }
        return found;
    }

    static boolean matches(AccessibilityNodeInfo root, boolean spaceActivity, boolean clicked) {
        List<AccessibilityNodeInfo> nodes = root.findAccessibilityNodeInfosByText("空友");
        if (nodes.isEmpty()) return false;
        try {
            Rect window = new Rect(), box = new Rect();
            root.getBoundsInScreen(window);
            for (AccessibilityNodeInfo n : nodes) {
                if (!n.isVisibleToUser() || n.isEditable() || !label(n)) continue;
                n.getBoundsInScreen(box);
                if (box.isEmpty() || !Rect.intersects(window, box)) continue;
                boolean top = box.centerY() < window.top + window.height() / 5;
                boolean selected = n.isSelected() || n.isChecked()
                        || String.valueOf(n.getContentDescription()).contains("已选中");
                boolean clickable = n.isClickable();
                AccessibilityNodeInfo parent = n.getParent();
                if (parent != null) {
                    selected |= parent.isSelected() || parent.isChecked();
                    clickable |= parent.isClickable();
                    parent.recycle();
                }
                boolean sibling = visibleLabel(root, "好友动态") || visibleLabel(root, "全部动态");
                boolean space = spaceActivity || sibling || visibleLabel(root, "与我相关")
                        || visibleLabel(root, "我的空间") || visibleLabel(root, "空间动态");
                if (Rules.qqMatch(selected, clicked, n.isHeading(), top, clickable, space, sibling))
                    return true;
            }
            return false;
        } finally {
            for (AccessibilityNodeInfo n : nodes) n.recycle();
        }
    }
}
