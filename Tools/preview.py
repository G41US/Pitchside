# Run by footballer.py when a preview folder is given: renders a line-up and face close-ups.
sc = bpy.context.scene
sc.render.engine = 'CYCLES'; sc.cycles.samples = 24; sc.cycles.use_denoising = False; sc.cycles.device = 'CPU'
sc.world = bpy.data.worlds.new('W'); sc.world.use_nodes = True
sc.world.node_tree.nodes['Background'].inputs[0].default_value = (.6, .7, .8, 1); sc.world.node_tree.nodes['Background'].inputs[1].default_value = .55
sun = bpy.data.objects.new('Sun', bpy.data.lights.new('Sun', 'SUN')); sun.data.energy = 3; sun.rotation_euler = (.8, .2, .5); sc.collection.objects.link(sun)
def lin(c): return tuple(x ** 2.2 for x in c) + (1,)
def material(name, c, img=None, rough=.6):
    mt = bpy.data.materials.new(name); mt.use_nodes = True; nt = mt.node_tree; bs = nt.nodes['Principled BSDF']; bs.inputs['Roughness'].default_value = rough
    if img:
        t = nt.nodes.new('ShaderNodeTexImage'); t.image = bpy.data.images.load(f'{ROOT}/Assets/Resources/People/{img}.png')
        mx = nt.nodes.new('ShaderNodeMix'); mx.data_type = 'RGBA'; mx.blend_type = 'MULTIPLY'; mx.inputs[0].default_value = 1; mx.inputs[7].default_value = lin(c)
        nt.links.new(t.outputs[0], mx.inputs[6]); nt.links.new(mx.outputs[2], bs.inputs['Base Color'])
    else: bs.inputs['Base Color'].default_value = lin(c)
    return mt
looks = [((.36, .22, .15), 0, 'Hair_Buzz', 0), ((.27, .17, .12), 1, 'Hair_Afro', 2), ((.5, .33, .23), 2, 'Hair_Short', 1), ((.9, .7, .58), 3, 'Hair_Short', 1), ((.8, .6, .47), 4, 'Hair_Swept', 2), ((.88, .69, .54), 5, 'Hair_Mohawk', 0)]
kit = [material('kShirt', (.78, .08, .1)), material('kShorts', (.92, .92, .92)), material('kSocks', (.78, .08, .1)), material('kBoots', (.08, .08, .09), rough=.35)]
eyeM = material('kEye', (1, 1, 1), 'Eye', .15)
for i, (tone, fc, hr, sk) in enumerate(looks):
    hm = material(f'h{i}', (.06, .045, .04) if i != 3 else (.36, .23, .12), rough=.8)
    for o in (parts[0], parts[1], hairs_ob[hr]):
        c = o.copy(); c.data = o.data.copy(); c.parent = None; c.modifiers.clear(); sc.collection.objects.link(c); c.location.x = i * 1.0 - 2.5
        c.rotation_euler.z = 0 if i != 2 else 0
        if c.data.shape_keys: c.data.shape_keys.key_blocks[f'Face{fc}'].value = 1
        ms = [material(f's{i}', tone, f'Skin{sk}', .5), eyeM] if o is parts[0] else kit if o is parts[1] else [hm]
        for k, x2 in enumerate(ms): c.data.materials[k] = x2
for o in parts + list(hairs_ob.values()): o.hide_render = True
cam = bpy.data.objects.new('Cam', bpy.data.cameras.new('Cam')); sc.collection.objects.link(cam); sc.camera = cam
def shot(name, pos, look, lens, w, h):
    cam.location = pos; cam.rotation_euler = (Vector(look) - Vector(pos)).to_track_quat('-Z', 'Y').to_euler(); cam.data.lens = lens
    sc.render.resolution_x, sc.render.resolution_y = w, h; sc.render.filepath = f'{PREVIEW}/{name}.png'; bpy.ops.render.render(write_still=True)
shot('body', (-1.3, -4.2, 1.2), (-2.5, 0, .92), 75, 620, 760)
shot('back', (-3.4, 4.2, 1.4), (-2.5, 0, .95), 75, 620, 760)
for i in range(6): shot(f'face{i}', (i - 2.5 + .35, -1.05, 1.70), (i - 2.5, 0, 1.68), 85, 400, 460)
shot('neck1', (-2.5 + 1.0, .2, 1.75), (-2.5, 0, 1.55), 85, 400, 460)
shot('neck2', (-2.5 + .5, 1.0, 1.75), (-2.5, 0, 1.55), 85, 400, 460)
shot('neck3', (-2.5 -.3, -1.0, 1.65), (-2.5, 0, 1.55), 85, 400, 460)
# A running pose, to judge how the joints bend.
for c in [o for o in sc.objects if o.type == 'MESH' and o.parent is None]: c.hide_render = True
for o in parts + [hairs_ob['Hair_Afro']]: o.hide_render = False
for k, x2 in enumerate([material('p', (.36, .22, .15), 'Skin2', .5), eyeM]): parts[0].data.materials[k] = x2
for k, x2 in enumerate(kit): parts[1].data.materials[k] = x2
hairs_ob['Hair_Afro'].data.materials[0] = material('ph', (.05, .04, .04), rough=.8)
def bend(b, axis, deg):
    pb = ao.pose.bones[P + b]; bpy.context.view_layer.update()
    h = pb.head.copy(); pb.matrix = Matrix.Translation(h) @ Matrix.Rotation(np.radians(deg), 4, axis) @ Matrix.Translation(-h) @ pb.matrix
    bpy.context.view_layer.update()
bend('LeftArm', 'Y', 72); bend('RightArm', 'Y', -72); bend('LeftArm', 'X', 45); bend('RightArm', 'X', -40); bend('LeftForeArm', 'X', -80); bend('RightForeArm', 'X', -80)
bend('LeftUpLeg', 'X', 25); bend('LeftLeg', 'X', 75); bend('RightUpLeg', 'X', -65); bend('RightLeg', 'X', 70); bend('Spine', 'X', 8)
shot('run1', (2.6, -3.2, 1.2), (0, 0, .95), 75, 620, 760)
shot('run2', (3.4, 2.4, 1.5), (0, 0, .95), 75, 620, 760)
