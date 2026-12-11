import * as THREE from '../../lib/three/0.187.0/three.module.min.js';

// Metres, +Z forward. Each instance owns all of its shared GPU resources.
export function createAmbulance() {
    const group = new THREE.Group();
    group.name = 'DUG+ONG ambulance';
    const geometries = new Set();
    const materials = new Set();
    const textures = new Set();
    const geometry = value => { geometries.add(value); return value; };
    const material = (color, options = {}) => {
        const value = new THREE.MeshPhongMaterial({ color, shininess: 45, ...options });
        materials.add(value);
        return value;
    };
    const yellow = material('#eeb948');
    const shade = material('#d9a237');
    const crimson = material('#c61f35');
    const navy = material('#122b40', { shininess: 22 });
    const dark = material('#182b3c');
    const rack = material('#333b43');
    const paper = material('#f5f8fc');
    const silver = material('#e8eef3', { shininess: 95 });
    const rubber = material('#23242a', { shininess: 8 });
    const windowBack = material('#5b7a86', { shininess: 15 });
    const glass = material('#cfe0e6', { transparent: true, opacity: 0.24, depthWrite: false, shininess: 100 });
    const beacon = material('#c61f35', { emissive: '#32050b', shininess: 90 });
    const lamp = material('#fff6df', { emissive: '#30291a', shininess: 100 });
    const amber = material('#efa23b');
    const unitBox = geometry(new THREE.BoxGeometry(1, 1, 1));
    const cylinder = geometry(new THREE.CylinderGeometry(1, 1, 1, 32));
    const sphere = geometry(new THREE.SphereGeometry(1, 16, 12));
    const up = new THREE.Vector3(0, 1, 0);
    const direction = new THREE.Vector3();
    function mesh(shape, finish, x = 0, y = 0, z = 0, parent = group) {
        const part = new THREE.Mesh(shape, finish);
        part.position.set(x, y, z);
        part.castShadow = true;
        part.receiveShadow = true;
        parent.add(part);
        return part;
    }
    function box(w, h, d, finish, x, y, z, parent = group) {
        const part = mesh(unitBox, finish, x, y, z, parent);
        part.scale.set(w, h, d);
        return part;
    }
    function rod(a, b, radius, finish = rack) {
        const part = mesh(cylinder, finish);
        direction.set(b[0] - a[0], b[1] - a[1], b[2] - a[2]);
        part.position.set((a[0] + b[0]) / 2, (a[1] + b[1]) / 2, (a[2] + b[2]) / 2);
        part.scale.set(radius, direction.length(), radius);
        part.quaternion.setFromUnitVectors(up, direction.normalize());
        return part;
    }
    function disc(r, depth, finish, x, y, z, side = false) {
        const part = mesh(cylinder, finish, x, y, z);
        part.scale.set(r, depth, r);
        if (side) part.rotation.z = Math.PI / 2;
        else part.rotation.x = Math.PI / 2;
        return part;
    }
    function roundedShape(w, h, r) {
        const shape = new THREE.Shape();
        shape.moveTo(-w / 2 + r, -h / 2);
        shape.lineTo(w / 2 - r, -h / 2);
        shape.quadraticCurveTo(w / 2, -h / 2, w / 2, -h / 2 + r);
        shape.lineTo(w / 2, h / 2 - r);
        shape.quadraticCurveTo(w / 2, h / 2, w / 2 - r, h / 2);
        shape.lineTo(-w / 2 + r, h / 2);
        shape.quadraticCurveTo(-w / 2, h / 2, -w / 2, h / 2 - r);
        shape.lineTo(-w / 2, -h / 2 + r);
        shape.quadraticCurveTo(-w / 2, -h / 2, -w / 2 + r, -h / 2);
        return shape;
    }
    function extrude(shape, depth, bevel = 0.012) {
        const result = geometry(new THREE.ExtrudeGeometry(shape, {
            depth, steps: 1, curveSegments: 8, bevelEnabled: bevel > 0,
            bevelSegments: 2, bevelSize: bevel, bevelThickness: bevel
        }));
        result.translate(0, 0, -depth / 2);
        return result;
    }
    function rounded(w, h, d, r, finish, x, y, z) {
        return mesh(extrude(roundedShape(w, h, r), d), finish, x, y, z);
    }
    function textMaterial(text, width, height, size) {
        const canvas = document.createElement('canvas');
        canvas.width = width;
        canvas.height = height;
        const context = canvas.getContext('2d');
        context.clearRect(0, 0, width, height);
        context.fillStyle = '#122b40';
        context.font = `900 ${size}px Arial, Helvetica, sans-serif`;
        context.textAlign = 'center';
        context.textBaseline = 'middle';
        context.fillText(text, width / 2, height / 2 + 2, width - 24);
        const texture = new THREE.CanvasTexture(canvas);
        texture.colorSpace = THREE.SRGBColorSpace;
        textures.add(texture);
        return material('#ffffff', { map: texture, transparent: true, depthWrite: false });
    }
    function sidePart(shape, finish, side, x, y, z) {
        const part = mesh(shape, finish, side * x, y, z);
        part.rotation.y = side * Math.PI / 2;
        return part;
    }
    function roundel(radius, x, y, z, side) {
        disc(radius, 0.035, paper, x, y, z, true);
        disc(radius * 0.88, 0.044, crimson, x, y, z, true);
        box(0.052, radius * 1.18, radius * 0.32, paper, x + side * 0.028, y, z);
        box(0.052, radius * 0.32, radius * 1.18, paper, x + side * 0.028, y, z);
    }

    // A genuinely cut side silhouette: the wheel openings and window bays are holes.
    const body = new THREE.Shape();
    body.moveTo(-2.12, 0.46);
    body.lineTo(-1.87, 0.46);
    body.lineTo(-1.87, 0.39);
    body.absarc(-1.4, 0.39, 0.47, Math.PI, 0, true);
    body.lineTo(-0.93, 0.46);
    body.lineTo(0.93, 0.46);
    body.lineTo(0.93, 0.39);
    body.absarc(1.4, 0.39, 0.47, Math.PI, 0, true);
    body.lineTo(1.87, 0.46);
    body.lineTo(2.14, 0.46);
    body.lineTo(2.14, 1.12);
    body.quadraticCurveTo(2.14, 1.27, 1.98, 1.27);
    body.lineTo(1.4, 1.27);
    body.lineTo(0.91, 2.08);
    body.quadraticCurveTo(0.87, 2.16, 0.73, 2.16);
    body.lineTo(-1.96, 2.16);
    body.quadraticCurveTo(-2.12, 2.16, -2.12, 1.99);
    body.closePath();
    const windowZ = [-1.77, -1.17, -0.57, 0.03, 0.63];
    for (const z of windowZ) {
        const points = roundedShape(0.49, 0.47, 0.045).getPoints(8);
        const opening = new THREE.Path();
        opening.setFromPoints(points.map(point => new THREE.Vector2(point.x + z, point.y + 1.73)));
        body.holes.push(opening);
    }
    const bodyGeometry = extrude(body, 0.065, 0.015);
    for (const side of [-1, 1]) {
        const panel = mesh(bodyGeometry, yellow, side * 0.84);
        panel.rotation.y = -Math.PI / 2;
    }
    rounded(1.48, 0.49, 4.13, 0.12, shade, 0, 0.99, 0);
    rounded(1.66, 1.55, 0.10, 0.14, yellow, 0, 1.33, -2.075);
    rounded(1.71, 0.13, 2.93, 0.06, yellow, 0, 2.12, -0.63);
    rounded(1.83, 0.14, 3.15, 0.065, crimson, 0, 2.225, -0.61);
    rounded(1.70, 0.037, 3.11, 0.015, dark, 0, 2.135, -0.61);
    // The short nose has a rounded shoulder and a subtle taper toward the grille.
    const hood = rounded(1.57, 0.24, 0.91, 0.11, yellow, 0, 1.17, 1.68);
    const hoodPosition = hood.geometry.getAttribute('position');
    for (let i = 0; i < hoodPosition.count; i++) {
        const taper = 1 - 0.055 * (hoodPosition.getZ(i) / 0.91 + 0.5);
        hoodPosition.setX(i, hoodPosition.getX(i) * taper);
    }
    hood.geometry.computeVertexNormals();
    rounded(1.46, 0.65, 0.10, 0.10, yellow, 0, 0.82, 2.10);
    rounded(1.78, 0.13, 0.17, 0.055, dark, 0, 0.47, 2.17);
    rounded(0.79, 0.30, 0.035, 0.055, dark, 0, 0.84, 2.172);
    for (const y of [0.75, 0.81, 0.87, 0.93]) box(0.66, 0.012, 0.014, rack, 0, y, 2.196);
    for (const x of [-0.57, 0.57]) {
        disc(0.151, 0.055, dark, x, 1.02, 2.16);
        disc(0.128, 0.067, silver, x, 1.02, 2.176);
        disc(0.103, 0.073, lamp, x, 1.02, 2.19);
        rounded(0.14, 0.048, 0.03, 0.02, amber, x, 0.70, 2.173);
    }
    // Sloped split windshield, dark surround, and two small wipers.
    const windscreen = new THREE.Group();
    windscreen.position.set(0, 1.715, 1.16);
    windscreen.rotation.x = -Math.atan2(0.49, 0.81);
    group.add(windscreen);
    const windshieldFrame = extrude(roundedShape(1.65, 0.83, 0.065), 0.035);
    mesh(windshieldFrame, dark, 0, 0, 0, windscreen);
    const windshieldPane = extrude(roundedShape(0.735, 0.70, 0.035), 0.014, 0.003);
    for (const x of [-0.396, 0.396]) {
        mesh(windshieldPane, windowBack, x, 0, 0.026, windscreen);
        mesh(windshieldPane, glass, x, 0, 0.039, windscreen);
        const wiper = box(0.023, 0.29, 0.018, dark, x, -0.19, 0.057, windscreen);
        wiper.rotation.z = -0.45;
    }

    const windowFrame = extrude(roundedShape(0.54, 0.52, 0.06), 0.027, 0.007);
    const windowPane = extrude(roundedShape(0.47, 0.45, 0.035), 0.008, 0.003);
    const shoulders = geometry(new THREE.CapsuleGeometry(0.095, 0.17, 4, 12));
    const sideLabel = textMaterial('DUG+ONG', 1024, 160, 125);
    const sideLabelPlane = geometry(new THREE.PlaneGeometry(1.64, 0.27));
    const signText = textMaterial('DUGTONG NG BUHAY', 1536, 192, 130);
    const signTextPlane = geometry(new THREE.PlaneGeometry(2.02, 0.245));
    for (const side of [-1, 1]) {
        for (let i = 0; i < windowZ.length; i++) {
            const z = windowZ[i];
            sidePart(windowFrame, dark, side, 0.874, 1.73, z);
            sidePart(windowPane, windowBack, side, 0.895, 1.73, z);
            if (i % 2 === 0) {
                const head = mesh(sphere, navy, side * 0.908, 1.77, z);
                head.scale.set(0.025, 0.087, 0.079);
                const shoulder = mesh(shoulders, navy, side * 0.908, 1.60, z);
                shoulder.rotation.x = Math.PI / 2;
                shoulder.scale.set(0.25, 0.85, 0.8);
            }
            sidePart(windowPane, glass, side, 0.934, 1.73, z);
            const glint = box(0.006, 0.25, 0.012, silver, side * 0.944, 1.77, z - side * 0.14);
            glint.rotation.x = -0.35;
        }
        box(0.035, 0.085, 3.99, crimson, side * 0.885, 1.237, -0.075);
        box(0.039, 0.026, 3.99, paper, side * 0.889, 1.178, -0.075);
        box(0.041, 0.067, 3.99, navy, side * 0.891, 1.13, -0.075);
        sidePart(sideLabelPlane, sideLabel, side, 0.914, 0.85, -0.08);
        roundel(0.185, side * 0.907, 1.02, 1.86, side);
        box(0.04, 0.035, 0.15, dark, side * 0.897, 1.40, 0.63);
        // Cabin door seam and low running step.
        box(0.009, 0.78, 0.012, shade, side * 0.887, 0.85, 0.91);
        rounded(0.22, 0.065, 0.77, 0.027, dark, side * 0.82, 0.43, 0.35);
        rod([side * 0.85, 1.43, 1.05], [side * 1.015, 1.56, 1.02], 0.018);
        rounded(0.12, 0.21, 0.065, 0.035, dark, side * 1.015, 1.64, 1.02);
        rounded(0.094, 0.175, 0.01, 0.025, silver, side * 1.015, 1.64, 0.981);
    }

    const tyreProfile = [[0.18, -0.115], [0.29, -0.115], [0.35, -0.09], [0.38, -0.055],
        [0.39, -0.025], [0.39, 0.025], [0.38, 0.055], [0.35, 0.09], [0.29, 0.115], [0.18, 0.115], [0.18, -0.115]];
    const tyre = geometry(new THREE.LatheGeometry(tyreProfile.map(([r, w]) => new THREE.Vector2(r, w)), 32));
    const rim = geometry(new THREE.TorusGeometry(0.205, 0.016, 8, 32));
    const arch = geometry(new THREE.TorusGeometry(0.445, 0.032, 8, 32, Math.PI));
    for (const z of [-1.4, 1.4]) {
        rod([-0.84, 0.39, z], [0.84, 0.39, z], 0.065, rack);
        for (const side of [-1, 1]) {
            const wheel = mesh(tyre, rubber, side * 0.837, 0.39, z);
            wheel.rotation.z = Math.PI / 2;
            disc(0.22, 0.045, dark, side * 0.942, 0.39, z, true);
            const ring = mesh(rim, silver, side * 0.97, 0.39, z);
            ring.rotation.y = Math.PI / 2;
            for (let i = 0; i < 8; i++) {
                const a = i * Math.PI / 4;
                rod([side * 0.973, 0.39 + Math.cos(a) * 0.045, z + Math.sin(a) * 0.045],
                    [side * 0.973, 0.39 + Math.cos(a + 0.12) * 0.188, z + Math.sin(a + 0.12) * 0.188], 0.021, silver);
            }
            disc(0.063, 0.047, silver, side * 0.977, 0.39, z, true);
            const lip = mesh(arch, dark, side * 0.905, 0.39, z);
            lip.rotation.y = Math.PI / 2;
        }
    }

    // A restrained rack, two-sided sign, front medical roundel, and static beacons.
    for (const side of [-1, 1]) {
        for (const z of [-1.63, -0.63, 0.43]) rod([side * 0.69, 2.30, z], [side * 0.69, 2.43, z], 0.018);
        rod([side * 0.69, 2.43, -1.75], [side * 0.69, 2.43, 0.65], 0.021);
        disc(0.12, 0.045, dark, side * 0.68, 2.32, 0.75);
        const dome = mesh(sphere, beacon, side * 0.68, 2.38, 0.75);
        dome.scale.set(0.105, 0.115, 0.105);
    }
    for (const z of [-1.63, -0.63, 0.43]) rod([-0.69, 2.42, z], [0.69, 2.42, z], 0.018);
    const sign = rounded(0.085, 0.30, 2.17, 0.035, paper, 0, 2.565, -0.42);
    sign.name = 'Roof sign';
    for (const side of [-1, 1]) {
        sidePart(signTextPlane, signText, side, 0.058, 2.565, -0.42).name = 'Roof sign lettering';
        roundel(0.157, side * 0.035, 2.56, 1.12, side);
    }
    // Thin white curved bull horns on a small nose pedestal.
    disc(0.055, 0.06, silver, 0, 1.323, 1.94);
    for (const side of [-1, 1]) {
        const curve = new THREE.CubicBezierCurve3(new THREE.Vector3(0, 1.35, 1.94),
            new THREE.Vector3(side * 0.16, 1.33, 1.94), new THREE.Vector3(side * 0.25, 1.42, 1.94),
            new THREE.Vector3(side * 0.28, 1.51, 1.94));
        const horn = geometry(new THREE.TubeGeometry(curve, 12, 0.025, 8, false));
        const positions = horn.getAttribute('position');
        // Taper each tube ring toward the tip without extra meshes.
        for (let i = 0; i < positions.count; i++) {
            const t = Math.floor(i / 9) / 12;
            const center = curve.getPoint(t);
            const scale = 1 - t * 0.88;
            positions.setXYZ(i, center.x + (positions.getX(i) - center.x) * scale,
                center.y + (positions.getY(i) - center.y) * scale, center.z + (positions.getZ(i) - center.z) * scale);
        }
        horn.computeVertexNormals();
        mesh(horn, paper);
    }
    // Two five-petal sampaguita blossoms lie just above the painted hood.
    for (const [x, z, size] of [[0.39, 1.52, 1], [-0.31, 1.71, 0.78]]) {
        for (let i = 0; i < 5; i++) {
            const angle = i * Math.PI * 2 / 5;
            const petal = mesh(sphere, paper, x + Math.sin(angle) * 0.065 * size, 1.313, z + Math.cos(angle) * 0.065 * size);
            petal.scale.set(0.036 * size, 0.014, 0.073 * size);
            petal.rotation.y = angle;
        }
        const center = mesh(sphere, yellow, x, 1.33, z);
        center.scale.set(0.034 * size, 0.016, 0.034 * size);
    }

    // Distinct rear double doors, glazing, hinges, lamps and a treaded step.
    const rearDoor = extrude(roundedShape(0.71, 1.35, 0.055), 0.025, 0.008);
    const rearGlass = extrude(roundedShape(0.45, 0.43, 0.045), 0.018, 0.005);
    for (const side of [-1, 1]) {
        mesh(rearDoor, shade, side * 0.375, 1.30, -2.146);
        mesh(rearGlass, dark, side * 0.375, 1.70, -2.17);
        const pane = mesh(windowPane, windowBack, side * 0.375, 1.70, -2.188);
        pane.scale.set(0.85, 0.85, 1);
        box(0.055, 0.16, 0.035, silver, side * 0.087, 1.16, -2.182);
        for (const y of [0.89, 1.91]) box(0.09, 0.045, 0.044, rack, side * 0.72, y, -2.18);
        rounded(0.115, 0.29, 0.055, 0.035, dark, side * 0.74, 0.77, -2.167);
        rounded(0.082, 0.165, 0.063, 0.025, beacon, side * 0.74, 0.81, -2.179);
        rounded(0.082, 0.062, 0.063, 0.018, paper, side * 0.74, 0.685, -2.179);
    }
    box(1.54, 0.077, 0.028, crimson, 0, 1.237, -2.18);
    box(1.54, 0.052, 0.031, navy, 0, 1.14, -2.185);
    rounded(1.69, 0.105, 0.22, 0.035, dark, 0, 0.43, -2.22);
    for (let i = -5; i <= 5; i++) box(0.023, 0.006, 0.15, rack, i * 0.12, 0.488, -2.23);

    let disposed = false;
    return {
        group,
        dispose() {
            if (disposed) return;
            disposed = true;
            for (const resource of geometries) resource.dispose();
            for (const resource of materials) resource.dispose();
            for (const resource of textures) resource.dispose();
        }
    };
}
