// Passes the hand tracker of the page (window.FuriousHands, see WebGLTemplates/FuriousFuel/hands/hands.js) to the game.
mergeInto(LibraryManager.library, {
  FuriousHandsStart: function () { if (window.FuriousHands) window.FuriousHands.start(); },
  FuriousHandsStop: function () { if (window.FuriousHands) window.FuriousHands.stop(); },
  FuriousHandsNext: function () { if (window.FuriousHands) window.FuriousHands.next(); },
  FuriousHandsCenter: function () { if (window.FuriousHands) window.FuriousHands.center(); },
  FuriousHandsUnlock: function () { if (window.FuriousHands) window.FuriousHands.unlock(); },
  FuriousHandsRead: function () {
    var text = window.FuriousHands ? window.FuriousHands.read() : "";
    var size = lengthBytesUTF8(text) + 1, at = _malloc(size);
    stringToUTF8(text, at, size);
    return at;
  },
  FuriousHandsViewSize: function () {
    var view = window.FuriousHands && window.FuriousHands.view();
    return view ? (view.width << 16) | view.height : 0;
  },
  FuriousHandsDraw: function (texture) {
    var view = window.FuriousHands && window.FuriousHands.view(true);
    if (!view) return; // nothing new since the last call
    var bound = GLctx.getParameter(GLctx.TEXTURE_BINDING_2D);
    GLctx.bindTexture(GLctx.TEXTURE_2D, GL.textures[texture]);
    GLctx.pixelStorei(GLctx.UNPACK_FLIP_Y_WEBGL, true);
    GLctx.texSubImage2D(GLctx.TEXTURE_2D, 0, 0, 0, GLctx.RGBA, GLctx.UNSIGNED_BYTE, view);
    GLctx.pixelStorei(GLctx.UNPACK_FLIP_Y_WEBGL, false);
    GLctx.bindTexture(GLctx.TEXTURE_2D, bound);
  },
});
