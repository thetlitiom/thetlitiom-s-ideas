package cn.thetlitiom.focuslock;

/** One recovery per blocked Chrome session. Never keep the address or page title. */
final class ChromeRecovery {
    enum Page { UNKNOWN, OTHER, OVERVIEW, PIXIV }
    enum Action { NONE, RECOVER, BLOCK }
    static final long GRACE_MS = 15_000;

    private boolean pending;
    private long until;

    ChromeRecovery(boolean pending) { this.pending = pending; }

    boolean pending() { return pending; }

    Action observe(Page page, long now) {
        // Loading, typing and the tab switcher can all temporarily hide the address.
        if (page == Page.UNKNOWN) return Action.NONE;
        if (page == Page.OTHER || page == Page.OVERVIEW) {
            pending = false;
            until = 0;
            return Action.NONE;
        }
        if (now < until) return Action.NONE;
        if (pending) {
            pending = false;
            until = now + GRACE_MS;
            return Action.RECOVER;
        }
        pending = true;
        return Action.BLOCK;
    }

}
