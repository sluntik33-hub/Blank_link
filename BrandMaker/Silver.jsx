// Blank_link - silver interlock. Generated keyframes run without expressions or plug-ins.
// Run Blank_link.jsx from File > Scripts > Run Script File in After Effects.
(function () {
    var score = /*SCORE*/null;
    if (!score) throw new Error("Run the exported Blank_link.jsx, not the template.");
    var root = new File($.fileName).parent, assets = {}, i;
    var keys = score.names.concat(["Beam"]);
    for (i = 0; i < keys.length; ++i) {
        var file = new File(root.fsName + "/Layers/" + keys[i] + ".png");
        if (!file.exists) throw new Error("Missing " + file.fsName);
        assets[keys[i]] = file;
    }
    function transform(layer, property) {
        return layer.property("ADBE Transform Group").property(property);
    }
    function animate(property, frames, get) {
        var times = [], values = [];
        for (var k = 0; k < frames.length; ++k) {
            times.push(k / score.fps);
            values.push(get(frames[k]));
        }
        property.setValuesAtTimes(times, values);
    }
    function build(scene, folder) {
        var title = scene.dock ? "Blank_link - App entry" : "Blank_link - Silver master";
        var comp = app.project.items.addComp(title, scene.w, scene.h, 1, score.length, score.fps);
        comp.parentFolder = folder;
        var bg = comp.layers.addSolid([6/255,8/255,13/255], "Graphite", scene.w, scene.h, 1, score.length);
        bg.source.parentFolder = folder;
        animate(transform(bg,"ADBE Opacity"),scene.frames,function(f){return f[7][1];});
        function place(name, index, moving) {
            var layer = comp.layers.add(assets[name], score.length);
            layer.name = name;
            animate(transform(layer,"ADBE Position"),scene.frames,function(f){
                var p = f[index];
                return [p[0] + (moving ? (f[7][0]-.5)*p[2] : 0), p[1]];
            });
            animate(transform(layer,"ADBE Scale"),scene.frames,function(f){
                return [100*f[index][2]/layer.source.width,100*f[index][3]/layer.source.height];
            });
            animate(transform(layer,"ADBE Rotate Z"),scene.frames,function(f){return f[index][5];});
            if (name !== "Sweep")
                animate(transform(layer,"ADBE Opacity"),scene.frames,function(f){return f[index][4];});
            return layer;
        }
        for (var j = 0; j < score.names.length; ++j) {
            if (score.names[j] === "Sweep") {
                var light = place("Beam",j,true);
                var matte = place("Sweep",j,false);
                if (typeof light.setTrackMatte === "function") light.setTrackMatte(matte,TrackMatteType.ALPHA);
                else light.trackMatteType = TrackMatteType.ALPHA;
                matte.enabled = false;
            } else place(score.names[j],j,false);
        }
        return comp;
    }
    app.beginUndoGroup("Blank_link - Silver");
    try {
        if (!app.project) app.newProject();
        var folder = app.project.items.addFolder("Blank_link - Silver");
        for (i=0;i<keys.length;++i) {
            var key = keys[i];
            var opt = new ImportOptions(assets[key]);
            opt.sequence = false;
            assets[key] = app.project.importFile(opt);
            assets[key].parentFolder = folder;
        }
        var entry = build(score.scenes[0],folder);
        build(score.scenes[1],folder);
        entry.openInViewer();
    } finally { app.endUndoGroup(); }
}());
