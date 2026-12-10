// A JavaScript library for emcc (--js-library). It gives the managed code one
// C function, net_fetch, that starts a GET with the browser fetch API. The
// request does not block the page: when the answer arrives, this library copies
// the body into the buffer C# owns and calls the C# callback.
//
// The callback takes (id, status, length, cut):
//   id      the number C# gave to this request,
//   status  the HTTP status, or 0 when the request failed,
//   length  the number of bytes copied, or -1 when the request failed,
//   cut     1 when the body did not fit in the buffer, else 0.
mergeInto(LibraryManager.library, {
  net_fetch: function (urlPtr, bufferPtr, capacity, id, callbackPtr) {
    var url = UTF8ToString(urlPtr);
    var reply = wasmTable.get(callbackPtr);

    fetch(url, { mode: "cors" })
      .then(function (response) {
        return response.text().then(function (text) {
          return { status: response.status, text: text };
        });
      })
      .then(function (result) {
        var text = result.text == null ? "" : String(result.text);
        var size = lengthBytesUTF8(text) + 1;
        var cut = size > capacity ? 1 : 0;
        if (cut) size = capacity;
        stringToUTF8(text, bufferPtr, size);
        reply(id, result.status, size - 1, cut);
      })
      .catch(function () {
        reply(id, 0, -1, 0);
      });
  },
});
