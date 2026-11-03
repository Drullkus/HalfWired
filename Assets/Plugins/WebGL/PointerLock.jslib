var PointerLockLibrary = {
  $PointerLock: {
    armed: false,
    canvas: null,

    // Browsers grant the lock only inside a real input event handler.
    request: function () {
      var canvas = PointerLock.canvas;
      if (!PointerLock.armed || document.pointerLockElement === canvas) return;
      try {
        var result = canvas.requestPointerLock();
        if (result && result.catch) result.catch(function () {});
      } catch (e) {
      }
    }
  },

  PointerLock_SetArmed: function (armed) {
    if (!PointerLock.canvas) {
      PointerLock.canvas = Module.canvas;
      PointerLock.canvas.addEventListener('mousedown', PointerLock.request);
      PointerLock.canvas.addEventListener('mouseup', PointerLock.request);
    }
    PointerLock.armed = armed !== 0;
    if (!PointerLock.armed && document.pointerLockElement === PointerLock.canvas) document.exitPointerLock();
  },

  PointerLock_IsLocked: function () {
    return PointerLock.canvas !== null && document.pointerLockElement === PointerLock.canvas ? 1 : 0;
  }
};

autoAddDeps(PointerLockLibrary, '$PointerLock');
mergeInto(LibraryManager.library, PointerLockLibrary);
