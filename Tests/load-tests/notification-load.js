import http from 'k6/http';
import { check, sleep } from 'k6';

/**
 * Load test: Notification Retrieval Performance
 * 
 * Tests the Notifications endpoint to ensure it can handle concurrent access.
 * Typical scenario: users checking their notifications.
 * 
 * Run: k6 run Tests/load-tests/notification-load.js
 */

export const options = {
    stages: [
        { duration: '1m', target: 40 },    // Ramp-up
        { duration: '2m', target: 40 },    // Sustained load
        { duration: '1m', target: 0 },     // Ramp-down
    ],
    thresholds: {
        http_req_duration: ['p(95)<300', 'p(99)<600'],
        http_req_failed: ['rate<0.1'],
    },
};

const BASE_URL = __ENV.BASE_URL || 'http://localhost:5000';

export default function () {
    // Notification endpoints
    const notificationRes = http.get(`${BASE_URL}/Notifications`);
    check(notificationRes, {
        'Notification status ok': (r) => [200, 301, 302, 401, 403].includes(r.status),
        'Notification load time < 300ms': (r) => r.timings.duration < 300,
    });

    sleep(1);

    // API endpoint for notifications
    const apiRes = http.get(`${BASE_URL}/api/notifications?pageNumber=1&pageSize=20`);
    check(apiRes, {
        'API status ok': (r) => [200, 401, 403].includes(r.status),
        'API response time < 300ms': (r) => r.timings.duration < 300,
    });

    sleep(2);
}
