import * as THREE from '../../lib/three/0.187.0/three.module.min.js';
import { createAmbulance } from './model.js';
import { createScenery } from './scenery.js';

const defaultYaw = THREE.MathUtils.degToRad(56);
const orbitRadius = 8;
const elevation = THREE.MathUtils.degToRad(12);
const horizontalRadius = orbitRadius * Math.cos(elevation);
const orbitHeight = orbitRadius * Math.sin(elevation);

export function mountAmbulance(showcase) {
    const stage = showcase.querySelector('.ambulance-stage');
    const canvas = stage.querySelector('.ambulance-canvas');
    const attributes = { alpha: true, antialias: true };
    const context = canvas.getContext('webgl2', attributes);
    if (!context) {
        showcase.hidden = true;
        return;
    }

    const listeners = new AbortController();
    const options = { signal: listeners.signal };
    let renderer, model, observer, scenery, shadowLight;
    let frame = null;
    let pointer = null;
    let lastX = 0;
    let yaw = defaultYaw;
    let width = 0;
    let height = 0;
    let sizeChanged = false;

    function stop(reason = 'failure') {
        if (listeners.signal.aborted) return;
        if (reason !== 'pagehide') {
            canvas.hidden = true;
            showcase.hidden = true;
        }
        if (frame !== null) cancelAnimationFrame(frame);
        observer?.disconnect();
        listeners.abort();
        if (pointer !== null && canvas.hasPointerCapture(pointer)) canvas.releasePointerCapture(pointer);
        pointer = null;
        model?.dispose();
        scenery?.dispose();
        shadowLight?.shadow.dispose();
        renderer?.dispose();
        renderer?.forceContextLoss();
    }

    try {
        renderer = new THREE.WebGLRenderer({ canvas, context, ...attributes });
        renderer.setPixelRatio(1);
        renderer.setClearColor(0, 0);
        renderer.shadowMap.enabled = true;
        renderer.shadowMap.type = THREE.PCFShadowMap;

        model = createAmbulance();
        const scene = new THREE.Scene();
        model.group.traverse(part => {
            if (!part.isMesh) return;
            const finishes = Array.isArray(part.material) ? part.material : [part.material];
            part.castShadow = finishes.every(finish => !finish.transparent);
            part.receiveShadow = true;
        });
        scenery = createScenery();
        scene.add(model.group, scenery.group, new THREE.HemisphereLight(0xfff3df, 0x69778f, 0.65));
        const key = new THREE.DirectionalLight(0xffeed2, 1.45);
        key.position.set(3, 5, 4);
        shadowLight = new THREE.DirectionalLight(0xffeed2, 1.65);
        shadowLight.position.set(0.8, 10, 1);
        shadowLight.castShadow = true;
        shadowLight.shadow.mapSize.set(2048, 2048);
        Object.assign(shadowLight.shadow.camera, { left: -4, right: 4, top: 4, bottom: -4, near: 0.5, far: 20 });
        shadowLight.shadow.bias = -0.0004;
        shadowLight.shadow.normalBias = 0.008;
        shadowLight.shadow.radius = 3.5;
        const fill = new THREE.DirectionalLight(0xc6dbff, 0.55);
        fill.position.set(-4, 3, -5);
        scene.add(key, shadowLight, fill);

        const camera = new THREE.OrthographicCamera(-1, 1, 1, -1, 0.1, 40);
        const target = new THREE.Vector3(0, 1.18, 0);
        camera.position.set(horizontalRadius * Math.sin(defaultYaw), target.y + orbitHeight, horizontalRadius * Math.cos(defaultYaw));
        camera.lookAt(target);

        function render() {
            frame = null;
            if (width <= 0 || height <= 0) return;
            try {
                if (context.isContextLost()) return stop();
                if (sizeChanged) {
                    const aspect = width / height;
                    const halfHeight = Math.max(1.78, 2.96 / aspect);
                    const halfWidth = halfHeight * aspect;
                    camera.left = -halfWidth;
                    camera.right = halfWidth;
                    camera.top = halfHeight;
                    camera.bottom = -halfHeight;
                    camera.updateProjectionMatrix();

                    const scale = Math.min(window.devicePixelRatio, 1.5);
                    renderer.setSize(Math.max(1, Math.floor(width * scale)), Math.max(1, Math.floor(height * scale)), false);
                    sizeChanged = false;
                }
                model.group.rotation.y = defaultYaw - yaw;
                renderer.render(scene, camera);
                if (context.isContextLost()) return stop();

                canvas.hidden = false;
            } catch {
                stop();
            }
        }

        function invalidate() {
            if (frame === null) frame = requestAnimationFrame(render);
        }

        function rotateTo(nextYaw) {
            if (yaw === nextYaw) return;
            yaw = nextYaw;
            invalidate();
        }

        canvas.addEventListener('webglcontextlost', () => stop(), options);
        window.addEventListener('pagehide', event => {
            if (!event.persisted) stop('pagehide');
        }, options);
        canvas.addEventListener('pointerdown', event => {
            if (!event.isPrimary || event.button !== 0 || pointer !== null) return;
            canvas.setPointerCapture(event.pointerId);
            pointer = event.pointerId;
            lastX = event.clientX;
        }, options);
        canvas.addEventListener('pointermove', event => {
            if (event.pointerId !== pointer) return;
            rotateTo(yaw + (event.clientX - lastX) * 0.01);
            lastX = event.clientX;
        }, options);
        function endDrag(event) {
            if (event.pointerId === pointer) pointer = null;
        }
        for (const type of ['pointerup', 'pointercancel', 'lostpointercapture']) {
            canvas.addEventListener(type, endDrag, options);
        }

        observer = new ResizeObserver(([{ contentRect }]) => {
            if (width === contentRect.width && height === contentRect.height) return;
            width = contentRect.width;
            height = contentRect.height;
            sizeChanged = true;
            invalidate();
        });
        observer.observe(stage);
    } catch {
        stop();
    }
}
