1. Session id does not appear in the Chat status bar. Now I can see the issue! The `currentSessionId` variable is declared but never assigned. In the `init` case, the session ID is extracted but not stored in `currentSessionId`. 
2. Tool calls are being put in bubbles again. why did this change
3. Chat appearance > User & AI Text color do not update in the options. Are they bound?