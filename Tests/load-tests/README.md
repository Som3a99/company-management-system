# k6 Load Testing Documentation

This directory contains load tests using **k6**, a modern load testing tool designed for testing the performance and reliability of infrastructure and web applications.

## Overview

Load tests simulate multiple concurrent users accessing the application to measure performance under stress and identify bottlenecks.

## Prerequisites

- **k6** installed: https://k6.io/docs/getting-started/installation/
- A running instance of CompanyFlow ERP (default: `http://localhost:5000`)
- Internet connection (k6 cloud features require connectivity)

## Installation

### macOS (Homebrew)

```bash
brew install k6
```

### Windows (Chocolatey)

```bash
choco install k6
```

### Linux

```bash
sudo apt-key adv --keyserver hkp://keyserver.ubuntu.com:80 --recv-keys C5AD17C747E3415A3642D3D0787F7D4A5958E0B2
echo "deb https://dl.k6.io/deb stable main" | sudo tee /etc/apt/sources.list.d/k6.list
sudo apt-get update
sudo apt-get install k6
```

### Manual / All Platforms

Download from: https://github.com/grafana/k6/releases

## Test Files

| Script | Purpose | Typical Load | Duration |
|--------|---------|--------------|----------|
| `reporting-smoke.js` | Smoke test for reporting endpoints | 20 users spike | 2 min |
| `dashboard-load.js` | Executive dashboard sustained load | 20→50 users | 10 min |
| `task-api-load.js` | Task API performance under load | 30 users | 3 min |
| `department-crud-load.js` | Department CRUD endpoint performance | 25 users | 3 min |
| `notification-load.js` | Notification endpoint concurrent access | 40 users | 4 min |

## Running Tests

### Single Test

```bash
# Run from project root
k6 run Tests/load-tests/reporting-smoke.js

# Against production URL
k6 run -e BASE_URL=https://companyflow.runasp.net Tests/load-tests/dashboard-load.js

# With custom output
k6 run --out csv=results.csv Tests/load-tests/task-api-load.js
```

### All Tests Sequentially

```bash
#!/bin/bash
for test in Tests/load-tests/*.js; do
    echo "Running $test..."
    k6 run "$test"
    sleep 5
done
```

### Stress Test (Rapidly Increase Load)

```bash
# Modify stages in the script to increase load faster
# Or create a custom script with aggressive stages
k6 run -e BASE_URL=http://localhost:5000 Tests/load-tests/dashboard-load.js
```

### Cloud Test (Push Results to k6 Cloud)

Requires k6 login:

```bash
k6 login cloud  # First time only
k6 run --cloud Tests/load-tests/dashboard-load.js
```

## Key Metrics to Monitor

| Metric | Target | Interpretation |
|--------|--------|-----------------|
| `http_req_duration` | < 1 second (p95) | API response time satisfactory |
| `http_req_failed` | < 5% | 95%+ requests succeed |
| `iterations` | Completes as planned | Test runs without errors |
| `vus_max` | Reaches target | All virtual users acquired |

## Example Output

```
          /\      |‾‾| /‾‾/   /‾‾/
     /\  /  \     |  |/  /   /  /
    /  \/    \    |     (   /   ‾‾\
   /          \   |  |\  \ |  (‾)  |
  / __________ \  |__| \__\ \_____/ .io

     execution: local
        script: Tests/load-tests/dashboard-load.js

     data_received....................: 2.5 MB
     data_sent..........................: 1.2 MB
     http_req_blocked....................: avg=5.2ms
     http_req_connecting................: avg=1.8ms
     http_req_duration...................: avg=240ms p(95)=850ms p(99)=1.2s
     http_req_failed.....................: 3.5%
     http_req_receiving.................: avg=10ms
     http_req_sending....................: avg=2ms
     http_req_tls_handshaking...........: avg=0s
     http_req_waiting....................: avg=227ms
     http_reqs...........................: 1250
     iteration_duration..................: avg=3.1s
     iterations..........................: 250
     vus............................... : 0
     vus_max............................: 50

SUMMARY: 98% success rate, avg response 240ms, spike peak 1.2s
```

## Performance Targets for CompanyFlow

| Endpoint Type | Target P95 | Target P99 |
|---|---|---|
| Dashboard pages | < 1000ms | < 2000ms |
| API (data) | < 500ms | < 1000ms |
| Reporting | < 1500ms | < 3000ms |
| CRUD (Create/Read) | < 750ms | < 1500ms |
| Notifications | < 300ms | < 600ms |

## Interpreting Results

### Good ✅

```
http_req_failed: 0-2%          ← Almost all requests succeed
http_req_duration p(95): 500ms  ← 95% of requests are fast
```

### Warning ⚠️

```
http_req_failed: 5-10%         ← Some failures under load
http_req_duration p(95): 1000ms ← Approaching acceptable limits
```

### Poor ❌

```
http_req_failed: > 10%         ← Too many failures
http_req_duration p(95): > 2000ms ← Unacceptably slow
```

## Debugging Failed Tests

**If tests fail:**

1. **Check application health:**
   ```bash
   curl -i http://localhost:5000/Account/Login
   ```

2. **Check database connectivity:**
   - Verify database is running
   - Check SQL Server connection string

3. **Monitor server logs:**
   ```bash
   # If running on Windows
   Get-EventLog -LogName Application -Newest 50
   
   # If running in Docker
   docker logs <container-id>
   ```

4. **Inspect k6 output in verbose mode:**
   ```bash
   k6 run -v Tests/load-tests/reporting-smoke.js
   ```

5. **Reduce concurrent load for debugging:**
   - Edit the script's `stages` to use fewer users
   - Gradually increase to identify breaking point

## CI Integration

Add to GitHub Actions workflow:

```yaml
- name: Run load tests
  run: |
    k6 run --out csv=results.csv Tests/load-tests/reporting-smoke.js
    # Optionally fail if thresholds are exceeded
    if [ $? -ne 0 ]; then exit 1; fi
  continue-on-error: true  # Don't fail CI, just report
```

## Advanced Topics

### Custom Metrics

```javascript
import { Counter } from 'k6/metrics';

const sessionErrors = new Counter('session_errors');

// In test
if (res.status === 500) {
    sessionErrors.add(1);
}
```

### Parameterized Tests

```bash
k6 run -e USERS=100 -e DURATION=5m Tests/load-tests/dashboard-load.js
```

### Ramping Patterns

See `dashboard-load.js` for examples of different ramping strategies:
- **Linear ramp-up**: Smooth user addition
- **Spike**: Sudden traffic increase
- **Sawtooth**: Repeated spikes (real-world traffic patterns)

## References

- **k6 Documentation:** https://k6.io/docs/
- **HTTP Checks:** https://k6.io/docs/javascript-api/k6-http/response-k-xml/
- **Metrics:** https://k6.io/docs/javascript-api/k6-metrics/
- **Cloud Integration:** https://cloud.k6.io/

## Troubleshooting

| Problem | Solution |
|---------|----------|
| "Connection refused" | Ensure app is running on BASE_URL |
| "No such file" | Run `k6` commands from project root |
| "Module not found" | Update k6: `k6 version` |
| "High failure rate" | Increase target response time thresholds, check server resources |
| "Test hangs" | Add timeout limits, check for infinite loops in test code |

---

**Last Updated:** March 2026  
**Maintained By:** QA Team
