// Generate isolated Unity projects using the exact packages already resolved by Client.
const fs = require('fs');
const path = require('path');
const name = process.argv[2] || "StandardPC";
if (!["Minimal","StandardPC","Extended"].includes(name)) throw Error("Invalid template");
const template = path.join(__dirname, "Templates", name);
const project = path.resolve(__dirname,"../Output/Framework",name);
for(const folder of ['Assets','ProjectSettings','Packages']) fs.mkdirSync(path.join(project,folder),{recursive:true});
fs.copyFileSync(path.join(template,'ProjectSettings/ProjectVersion.txt'),path.join(project,'ProjectSettings/ProjectVersion.txt'));
const pack = path.join(project,'Packages');
const manifest = require(path.join(template,'Packages/manifest.json'));
const cache = path.resolve(__dirname,'../Client/Library/PackageCache');
const add = id => {
    if (id.startsWith('com.studio.')) return;
    const local = path.join(cache,id);
    if (!fs.existsSync(path.join(local,'package.json'))) return;
    const info = require(path.join(local,'package.json'));
    for (const child of Object.keys(info.dependencies || {})) {
        if (!(child in manifest.dependencies)) {
            manifest.dependencies[child] = info.dependencies[child];
            add(child);
        }
    }
    if (!id.startsWith('com.unity.modules.'))
        manifest.dependencies[id] = "file:"+path.relative(pack,local).replaceAll("\\","/");
};
for(const id of Object.keys(manifest.dependencies)){
    if(id.startsWith("com.studio.")){
        manifest.dependencies[id]="file:"+path.relative(pack,path.join(__dirname,"Packages",id)).replaceAll("\\","/");
        for(const [key,value] of Object.entries(require(path.join(__dirname,'Packages',id,'package.json')).dependencies))
            if(!key.startsWith("com.studio.")) manifest.dependencies[key]=value;
    }
}
for(const id of Object.keys(manifest.dependencies)) add(id);
fs.writeFileSync(path.join(pack,'manifest.json'),JSON.stringify(manifest,null,2));
console.log(project);
