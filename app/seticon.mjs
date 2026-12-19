import * as ResEdit from 'resedit';
import fs from 'fs';
const file = 'dist/win-unpacked/Rust Server.exe';
const exe = ResEdit.NtExecutable.from(fs.readFileSync(file), { ignoreCert: true });
const res = ResEdit.NtExecutableResource.from(exe);
const ico = ResEdit.Data.IconFile.from(fs.readFileSync('icon.ico'));
const groups = ResEdit.Resource.IconGroupEntry.fromEntries(res.entries);
const gid = groups.length ? groups[0].id : 1, lang = groups.length ? groups[0].lang : 1033;
ResEdit.Resource.IconGroupEntry.replaceIconsForResource(res.entries, gid, lang, ico.icons.map(i => i.data));
const vi = ResEdit.Resource.VersionInfo.fromEntries(res.entries)[0];
if (vi) { vi.setStringValues({ lang: 1033, codepage: 1200 }, { ProductName: 'Rust Server', FileDescription: 'Rust Server', CompanyName: 'BottleOfLean', LegalCopyright: 'BottleOfLean', OriginalFilename: 'Rust Server.exe' });
  vi.setFileVersion(0, 2, 1, 0, 1033); vi.setProductVersion(0, 2, 1, 0, 1033); vi.outputToResourceEntries(res.entries); }
res.outputResource(exe);
fs.writeFileSync(file, Buffer.from(exe.generate()));
console.log('icon set, groups', groups.length);
