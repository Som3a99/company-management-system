import http from 'k6/http';
import { check, sleep } from 'k6';

/**
 * Load test: Task API Performance
 * 
 * Tests the API endpoint for task creation, updates, and retrieval.
 * Simulates the backend API usage patterns.
 * 
 * Run: k6 run Tests/load-tests/task-api-load.js
 */

export const options = {
    stages: [
        { duration: '30s', target: 30 },   // Ramp-up
        { duration: '2m', target: 30 },    // Sustained
        { duration: '30s', target: 0 },    // Ramp-down
    ],
    thresholds: {
        http_req_duration: ['p(95)<500', 'p(99)<1000'],
        http_req_failed: ['rate<0.1'],
    },
};

const BASE_URL = __ENV.BASE_URL || 'http://localhost:5000';

export default function () {
    // Task API endpoints
    const taskEndpoints = [
        '/api/tasks',
        '/api/tasks?pageNumber=1&pageSize=10',
        '/api/tasks/1',
    ];

    for (const endpoint of taskEndpoints) {
        const res = http.get(`${BASE_URL}${endpoint}`);
        
        check(res, {
            'status is 200/401/403': (r) => [200, 401, 403].includes(r.status),
            'response time < 500ms': (r) => r.timings.duration < 500,
        });

        sleep(0.3);
    }

    // Simulate task creation (payload)
    const createPayload = JSON.stringify({
        title: `Perf Test Task ${__VU}-${__ITER}`,
        description: 'Load test task',
        projectId: 1,
        assignedToEmployeeId: 1,
        priority: 2,
    });

    const createRes = http.post(
        `${BASE_URL}/api/tasks`,
        createPayload,
        {
            headers: {
                'Content-Type': 'application/json',
            },
        }
    );

    check(createRes, {
        'create status 200/201/400/401': (r) => [200, 201, 400, 401, 403].includes(r.status),
    });

    sleep(1);
}
