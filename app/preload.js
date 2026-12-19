const { contextBridge, ipcRenderer } = require('electron');
contextBridge.exposeInMainWorld('api', {
  call: (name, ...args) => ipcRenderer.invoke('rs', name, args),
  on: cb => ipcRenderer.on('rs-event', (e, m) => cb(m)),
  size: f => ipcRenderer.send('rs-size', f),
});
