mergeInto(LibraryManager.library, {
  UttPickLargeWorkbook__deps: ['$FS'],
  UttPickLargeWorkbook: function (receiverPtr, pathPtr) {
    const receiver = UTF8ToString(receiverPtr);
    const path = UTF8ToString(pathPtr);
    const input = document.createElement('input');
    input.type = 'file';
    input.accept = '.xlsx';
    input.style.display = 'none';
    let finished = false;
    const complete = (message) => {
      if (finished) return;
      finished = true;
      input.remove();
      SendMessage(receiver, 'ReceiveLargeWorkbook', message);
    };
    input.addEventListener('cancel', () => complete(''), { once: true });
    input.addEventListener('change', async () => {
      const file = input.files[0];
      if (!file) { complete(''); return; }
      if (!/\.xlsx$/i.test(file.name)) { complete('Chọn workbook XLSX.'); return; }
      let handle;
      let failure;
      try {
        const storage = navigator.storage && navigator.storage.estimate
          ? await navigator.storage.estimate() : null;
        if (storage && storage.quota - storage.usage < file.size)
          throw new Error('Dung lượng lưu trữ trình duyệt không đủ.');
        handle = FS.open(path, 'w');
        const block = 512 * 1024;
        let last = -5;
        for (let offset = 0; offset < file.size; offset += block) {
          const chunk = new Uint8Array(await file.slice(offset, offset + block).arrayBuffer());
          FS.write(handle, chunk, 0, chunk.length, offset);
          const progress = Math.floor(100 * (offset + chunk.length) / file.size);
          if (progress >= last + 5) {
            last = progress;
            SendMessage(receiver, 'LargeWorkbookProgress', String(progress));
          }
        }
      } catch (error) {
        failure = error.message || 'Không đọc được workbook.';
      } finally {
        if (handle) FS.close(handle);
      }
      complete(failure || 'OK');
    }, { once: true });
    document.body.appendChild(input);
    input.click();
  },
  UttDownloadLargeWorkbook__deps: ['$FS'],
  UttDownloadLargeWorkbook: function (namePtr, pathPtr) {
    const name = UTF8ToString(namePtr);
    const path = UTF8ToString(pathPtr);
    const size = FS.stat(path).size;
    const handle = FS.open(path, 'r');
    const parts = [];
    try {
      for (let offset = 0; offset < size; offset += 1024 * 1024) {
        const bytes = new Uint8Array(Math.min(size - offset, 1024 * 1024));
        FS.read(handle, bytes, 0, bytes.length, offset);
        parts.push(bytes);
      }
    } finally { FS.close(handle); }
    const url = URL.createObjectURL(new Blob(parts, {
      type: name.endsWith('.zip') ? 'application/zip' : 'application/vnd.openxmlformats-officedocument.spreadsheetml.sheet'
    }));
    const element = document.createElement('a');
    element.href = url;
    element.download = name;
    document.body.appendChild(element);
    element.click();
    element.remove();
    setTimeout(() => URL.revokeObjectURL(url), 30000);
  },
  UttPickWorkbook: function (receiverPtr) {
    const receiver = UTF8ToString(receiverPtr);
    const input = document.createElement('input');
    input.type = 'file';
    input.accept = '.xlsx,application/vnd.openxmlformats-officedocument.spreadsheetml.sheet';
    input.style.display = 'none';
    const complete = (value) => {
      input.remove();
      SendMessage(receiver, 'ReceiveWorkbook', value);
    };
    input.addEventListener('cancel', () => complete(''), { once: true });
    input.addEventListener('change', () => {
      const file = input.files[0];
      if (!file) { complete(''); return; }
      if (!/\.xlsx$/i.test(file.name) || file.size > 16 * 1024 * 1024) {
        complete('!Chọn tệp XLSX tối đa 16 MB.');
        return;
      }
      const reader = new FileReader();
      reader.onload = () => complete(String(reader.result).split(',')[1]);
      reader.onerror = () => complete('!Không đọc được tệp.');
      reader.readAsDataURL(file);
    }, { once: true });
    document.body.appendChild(input);
    input.click();
  },
  UttSyncAim2Seed: function () {
    Module.idbvfsSyncfs();
  },
  UttPersistInfrastructure__deps: ['$IDBFS', '$FS'],
  UttPersistInfrastructure: function (pathPtr, receiverPtr, messagePtr) {
    const path = UTF8ToString(pathPtr);
    const receiver = UTF8ToString(receiverPtr);
    const message = UTF8ToString(messagePtr);
    const failed = () => SendMessage(receiver, 'ReceiveInfrastructurePersistence',
      'Chưa lưu được vào trình duyệt. Dữ liệu vẫn mở trong phiên này. Hãy xuất Excel trước khi rời trang.');
    const snapshot = new Map();
    try {
      // Copy the committed SQLite pages before the next edit can change them.
      const directory = FS.stat(path);
      snapshot.set(path, { timestamp: directory.mtime, mode: directory.mode });
      for (const name of FS.readdir(path)) {
        if (name === '.' || name === '..') continue;
        const key = path + '/' + name;
        const stat = FS.stat(key);
        snapshot.set(key, { timestamp: stat.mtime, mode: stat.mode, contents: FS.readFile(key) });
      }
    } catch (error) {
      console.error('Infrastructure database snapshot failed', error);
      failed();
      return;
    }

    IDBFS.getDB('/idbfs', (error, db) => {
      if (error) { failed(); return; }
      try {
        const transaction = db.transaction([IDBFS.DB_STORE_NAME], 'readwrite');
        const store = transaction.objectStore(IDBFS.DB_STORE_NAME);
        const keys = store.getAllKeys(IDBKeyRange.bound(path, path + '/\uffff'));
        keys.onsuccess = () => {
          for (const key of keys.result) {
            if (!snapshot.has(key)) store.delete(key);
          }
          for (const [key, entry] of snapshot) store.put(entry, key);
        };
        transaction.oncomplete = () => SendMessage(receiver, 'ReceiveInfrastructurePersistence', message);
        transaction.onabort = failed;
      } catch (failure) {
        console.error('Infrastructure database persistence failed', failure);
        failed();
      }
    });
  },
  UttDownloadWorkbook: function (namePtr, data, size) {
    const name = UTF8ToString(namePtr);
    const blob = new Blob([HEAPU8.slice(data, data + size)], {
      type: 'application/vnd.openxmlformats-officedocument.spreadsheetml.sheet'
    });
    const url = URL.createObjectURL(blob);
    const link = document.createElement('a');
    link.href = url;
    link.download = name;
    document.body.appendChild(link);
    link.click();
    link.remove();
    setTimeout(() => URL.revokeObjectURL(url), 1000);
  }
});
