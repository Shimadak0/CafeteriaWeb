// Prueba de carga para los RNF de rendimiento (Sprint 7 · QA).
// Requiere k6 (https://k6.io). Ejecutar:
//   k6 run -e URL=https://cafeteriaweb-production.up.railway.app pruebas/carga-k6.js
//
// Criterios del ERS que revisa:
//  - 100 usuarios simultáneos.
//  - La página principal carga en 3 s o menos (p95).
//  - Menos de 1 error por cada 500 peticiones (tasa < 0.2 %).
import http from "k6/http";
import { check, sleep } from "k6";

const URL = __ENV.URL || "http://localhost:5025";

export const options = {
    stages: [
        { duration: "30s", target: 100 },
        { duration: "2m", target: 100 },
        { duration: "15s", target: 0 },
    ],
    thresholds: {
        http_req_duration: ["p(95)<3000"],
        "http_req_duration{pagina:salud}": ["p(95)<1500"],
        http_req_failed: ["rate<0.002"],
    },
};

export default function () {
    const login = http.get(`${URL}/login`, { tags: { pagina: "login" } });
    check(login, { "login responde 200": r => r.status === 200 });

    const salud = http.get(`${URL}/salud`, { tags: { pagina: "salud" } });
    check(salud, { "base de datos disponible": r => r.status === 200 });

    http.get(`${URL}/app.css`, { tags: { pagina: "estaticos" } });
    sleep(1);
}
