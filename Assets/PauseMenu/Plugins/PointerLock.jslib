// Web builds: lets PauseMenu ask the browser whether the mouse is still locked to the game.
// The browser frees the mouse when the player presses Esc, often without passing the key to the game.
mergeInto(LibraryManager.library, {
  PauseMenu_IsPointerLocked: function () {
    return (document.pointerLockElement || document.mozPointerLockElement || document.webkitPointerLockElement) ? 1 : 0;
  }
});
