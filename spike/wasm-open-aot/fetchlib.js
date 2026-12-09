// A JavaScript library for emcc (--js-library). It gives the managed code one
// C function, net_fetch, that does a synchronous GET and copies the body into a
// buffer that C# owns. Synchronous XHR is deprecated, but it is the simplest way
// to prove that HTTP works at all from NativeAOT-LLVM.
//
// Returns the number of bytes written, or -1 on a network error.
mergeInto(LibraryManager.library, {
  net_fetch: function (urlPtr, bufferPtr, capacity, statusPtr) {
    var url = UTF8ToString(urlPtr);
    var xhr = new XMLHttpRequest();
    try {
      xhr.open('GET', url, false);
      xhr.send(null);
    } catch (error) {
      HEAP32[statusPtr >> 2] = 0;
      return -1;
    }

    var text = xhr.responseText || '';
    var size = lengthBytesUTF8(text) + 1;
    if (size > capacity) size = capacity;
    stringToUTF8(text, bufferPtr, size);
    HEAP32[statusPtr >> 2] = xhr.status;
    return size - 1;
  }
});
