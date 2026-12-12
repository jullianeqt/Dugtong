import * as THREE from '../../lib/three/0.187.0/three.module.min.js';

// Local X runs across the card; local -Z goes behind the turning vehicle.
export function createScenery() {
    const group = new THREE.Group();
    group.rotation.y = THREE.MathUtils.degToRad(56);
    const geometries = new Set();
    const materials = new Set();
    const textures = new Set();
    let disposed = false;
    let seed = 314159;
    const random = () => {
        seed = (Math.imul(seed, 1664525) + 1013904223) >>> 0;
        return seed / 4294967296;
    };
    const geometry = value => { geometries.add(value); return value; };
    function material(color, extra = {}) {
        const value = new THREE.MeshPhongMaterial({ color, flatShading: true, shininess: 8, ...extra });
        materials.add(value);
        return value;
    }
    const paint = {
        grass: material('#9fbd91'),
        leaf: material('#6d9a77'), leafLight: material('#8bb18a'),
        road: material('#d8d4c5'), curb: material('#eee8d9'), paper: material('#f5f8fc'),
        bamboo: material('#ac9168'), wall: material('#d2ba89'), weave: material('#bda476'),
        thatch: material('#a98b59'),
        stone: material('#c8c9b4'), mountain: material('#8dabb2'), ridge: material('#9bb5b9'),
        earth: material('#aaa481'), crimson: material('#c61f35'), mango: material('#eeb948'),
        navy: material('#122b40')
    };
    const box = geometry(new THREE.BoxGeometry(1, 1, 1));
    const ball = geometry(new THREE.IcosahedronGeometry(1, 1));
    const pole = geometry(new THREE.CylinderGeometry(1, 1, 1, 7));
    const mound = geometry(new THREE.SphereGeometry(1, 12, 6, 0, Math.PI * 2, 0, Math.PI / 2));
    function mesh(shape, finish, parent, x, y, z, sx = 1, sy = 1, sz = 1) {
        const part = new THREE.Mesh(shape, finish);
        part.position.set(x, y, z);
        part.scale.set(sx, sy, sz);
        parent.add(part);
        return part;
    }
    function block(parent, finish, x, y, z, sx, sy, sz) {
        return mesh(box, finish, parent, x, y, z, sx, sy, sz);
    }
    function segment(parent, finish, a, b, radius) {
        const delta = new THREE.Vector3().subVectors(b, a);
        const part = mesh(pole, finish, parent, (a.x + b.x) / 2, (a.y + b.y) / 2, (a.z + b.z) / 2, radius, delta.length(), radius);
        part.quaternion.setFromUnitVectors(new THREE.Vector3(0, 1, 0), delta.normalize());
        return part;
    }
    function place(name, x, depth) {
        const item = new THREE.Group();
        item.name = name;
        item.position.set(x, 0, -depth);
        group.add(item);
        return item;
    }

    // The fixed road follows world +Z, parallel to the vehicle's reset heading.
    const lawn = block(group, paint.grass, 0, -0.07, -3, 36, 0.06, 16);
    lawn.receiveShadow = true;
    const road = new THREE.Group();
    road.rotation.y = -group.rotation.y;
    group.add(road);
    const paving = block(road, paint.road, 0, -0.035, -2, 4.2, 0.06, 24);
    paving.receiveShadow = true;
    for (const x of [-2.15, 2.15]) block(road, paint.curb, x, 0.015, -2, 0.1, 0.07, 24);
    for (let z = -13.5; z <= 9.5; z += 1.25) block(road, paint.paper, 0, 0.002, z, 0.07, 0.008, 0.63);

    // Layered, open silhouettes rather than a backdrop image.
    // Recede along view depth: preserve the summit's screen height while grounding the base.
    const volcano = place('Mayon', 1.25, 8.4);
    volcano.scale.set(1.16, 0.54, 1.16);
    const profile = [[1.48, 0], [1.13, 0.35], [0.82, 0.77], [0.56, 1.23], [0.36, 1.73], [0.22, 2.2], [0.16, 2.27]];
    mesh(geometry(new THREE.LatheGeometry(profile.map(([x, y]) => new THREE.Vector2(x, y)), 24)), paint.mountain, volcano, 0, 0, 0);
    for (let i = 0; i < 7; i++) {
        const angle = i * Math.PI * 2 / 7;
        for (let j = 0; j < profile.length - 1; j++) {
            const [r1, y1] = profile[j], [r2, y2] = profile[j + 1];
            segment(volcano, paint.ridge,
                new THREE.Vector3(Math.cos(angle) * (r1 + 0.005), y1, Math.sin(angle) * (r1 + 0.005)),
                new THREE.Vector3(Math.cos(angle) * (r2 + 0.005), y2, Math.sin(angle) * (r2 + 0.005)), 0.012);
        }
    }
    for (let i = 0; i < 3; i++) mesh(ball, paint.paper, volcano, 0.06 + i * 0.14, 2.31 + i * 0.035, 0, 0.14 + i * 0.025, 0.055, 0.1);

    for (const [x, d, height, width] of [[-2.12, 4.9, 1.78, 0.36], [-2.65, 5.1, 1.55, 0.32], [-1.57, 5.2, 1.58, 0.3]]) {
        const karst = place('Limestone karst', x, d);
        mesh(geometry(new THREE.CylinderGeometry(width * 0.69, width, height, 7, 2)), paint.wall, karst, 0, height / 2, 0);
        mesh(ball, paint.leaf, karst, 0, height, 0, width * 0.88, 0.17, width * 0.88);
    }
    for (const [x, d, size] of [[-0.8, 5.5, 0.65], [-1.3, 5.7, 0.5], [0.15, 5.4, 0.7], [3.2, 6.7, 0.5]]) {
        const hill = place('Chocolate hill', x, d);
        mesh(mound, x < 0 ? paint.earth : paint.leafLight, hill, 0, 0, 0, size, size * 0.75, size * 0.8);
    }

    const hut = place('Bahay kubo and parol', -2, 3.85);
    for (const x of [-0.49, 0.49]) for (const z of [-0.35, 0.35]) block(hut, paint.bamboo, x, 0.44, z, 0.055, 0.88, 0.055);
    block(hut, paint.bamboo, 0, 0.36, 0, 1.16, 0.08, 0.87);
    block(hut, paint.wall, 0, 0.76, 0, 1.04, 0.72, 0.73);
    for (let i = -4; i <= 4; i++) block(hut, paint.weave, i * 0.11, 0.75, 0.371, 0.015, 0.68, 0.012);
    for (let y = 0.48; y < 1.1; y += 0.13) block(hut, paint.weave, 0, y, 0.38, 1.04, 0.012, 0.012);
    block(hut, paint.navy, -0.2, 0.82, 0.39, 0.3, 0.29, 0.025);
    block(hut, paint.bamboo, -0.2, 0.82, 0.41, 0.025, 0.31, 0.025);
    block(hut, paint.bamboo, -0.2, 0.82, 0.41, 0.32, 0.025, 0.025);
    const roof = geometry(new THREE.ConeGeometry(1, 0.65, 4));
    const roofMesh = mesh(roof, paint.thatch, hut, 0, 1.4, 0, 0.99, 1, 0.78);
    roofMesh.rotation.y = Math.PI / 4;
    for (let i = 0; i < 3; i++) block(hut, paint.bamboo, 0.37, 0.1 + i * 0.1, 0.72 - i * 0.12, 0.32, 0.06, 0.18);
    segment(hut, paint.bamboo, new THREE.Vector3(0.21, 0.1, 0.83), new THREE.Vector3(0.21, 0.4, 0.42), 0.018);
    const star = new THREE.Shape();
    for (let i = 0; i < 10; i++) {
        const angle = Math.PI / 2 + i * Math.PI / 5;
        const radius = i % 2 ? 0.066 : 0.15;
        const x = Math.cos(angle) * radius, y = Math.sin(angle) * radius;
        if (i === 0) star.moveTo(x, y); else star.lineTo(x, y);
    }
    star.closePath();
    mesh(geometry(new THREE.ExtrudeGeometry(star, { depth: 0.025, bevelEnabled: false })), paint.crimson, hut, 0.47, 1.02, 0.46);
    mesh(ball, paint.mango, hut, 0.47, 1.02, 0.49, 0.045, 0.045, 0.025);
    block(hut, paint.bamboo, 0.47, 1.18, 0.47, 0.012, 0.13, 0.012);
    for (const x of [0.44, 0.5]) block(hut, paint.mango, x, 0.8, 0.47, 0.015, 0.15, 0.012);

    for (const [x, d, height] of [[-2.95, 3.9, 0.85], [-3.2, 5.2, 1.05], [3, 6.4, 0.8], [3.35, 6.8, 1], [-0.55, 5.5, 0.35]]) {
        const tree = place('Low-poly tree', x, d);
        mesh(pole, paint.bamboo, tree, 0, height * 0.35, 0, 0.055, height * 0.7, 0.055);
        for (let i = 0; i < 3; i++) mesh(ball, i % 2 ? paint.leafLight : paint.leaf, tree, (random() - 0.5) * 0.2, height * 0.72 + i * 0.08, (random() - 0.5) * 0.2, 0.25, 0.25, 0.24);
    }

    // A tapered, bent ribbon gives every coconut frond a drooping silhouette.
    const frondPoints = [0, 0, 0, 0.3, 0.2, 0, 0.62, 0.16, 0, 0.86, -0.1, 0];
    const vertices = [], indices = [];
    for (let i = 0; i < 4; i++) {
        const width = [0.025, 0.115, 0.085, 0.002][i];
        vertices.push(frondPoints[i * 3], frondPoints[i * 3 + 1], -width, frondPoints[i * 3], frondPoints[i * 3 + 1], width);
        if (i < 3) indices.push(i * 2, i * 2 + 1, i * 2 + 2, i * 2 + 1, i * 2 + 3, i * 2 + 2);
    }
    const frond = geometry(new THREE.BufferGeometry());
    frond.setAttribute('position', new THREE.Float32BufferAttribute(vertices, 3));
    frond.setIndex(indices);
    frond.computeVertexNormals();
    const palmLeaf = material('#4e806c', { side: THREE.DoubleSide });
    for (const [x, d, height, bend] of [[-2.55, 3.6, 1.65, 0.14], [2.55, 5.9, 1.65, -0.14]]) {
        const palm = place('Coconut palm', x, d);
        for (let i = 0; i < 7; i++) {
            const t = i / 7, next = (i + 1) / 7;
            segment(palm, paint.bamboo, new THREE.Vector3(bend * t * t, height * t, 0), new THREE.Vector3(bend * next * next, height * next, 0), 0.055 - i * 0.003);
        }
        for (let i = 0; i < 8; i++) {
            const leaf = mesh(frond, palmLeaf, palm, bend, height, 0, 0.62, 0.75, 0.62);
            leaf.rotation.y = i * Math.PI / 4;
            leaf.rotation.z = (i % 2) * 0.12;
        }
        for (let i = 0; i < 3; i++) mesh(ball, paint.thatch, palm, bend + (i - 1) * 0.09, height - 0.08, 0.05, 0.07, 0.08, 0.07);
    }
    const festive = place('Bunting', 0, 5.3);
    const flagShape = new THREE.Shape();
    flagShape.moveTo(-0.11, 0); flagShape.lineTo(0.11, 0); flagShape.lineTo(0, -0.22); flagShape.closePath();
    const flagGeometry = geometry(new THREE.ShapeGeometry(flagShape));
    const flagPaint = ['#c61f35', '#eeb948', '#146b78', '#122b40', '#f5f8fc'].map(color => material(color, { side: THREE.DoubleSide }));
    const lineY = x => 1.83 + 0.1 * (x / 2.6) ** 2;
    for (let x = -2.6; x < 2.6; x += 0.1) segment(festive, paint.bamboo, new THREE.Vector3(x, lineY(x), 0), new THREE.Vector3(x + 0.1, lineY(x + 0.1), 0), 0.008);
    for (let i = 0; i < 18; i++) {
        const x = -2.48 + i * 0.29;
        mesh(flagGeometry, flagPaint[i % flagPaint.length], festive, x, lineY(x), 0.01);
    }
    for (const [x, d, y, size] of [[-0.9, 6.4, 1.18, 0.32], [1.9, 6.2, 1.43, 0.28]]) {
        const cloud = place('Cloud', x, d);
        for (let i = 0; i < 4; i++) mesh(ball, paint.paper, cloud, i * size * 0.46, y + (i % 2) * 0.08, 0, size * 0.6, size * 0.3, size * 0.35);
    }

    return {
        group,
        dispose() {
            if (disposed) return;
            disposed = true;
            for (const shape of geometries) shape.dispose();
            for (const finish of materials) finish.dispose();
            for (const texture of textures) texture.dispose();
        }
    };
}
