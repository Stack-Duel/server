#!/usr/bin/env bash
set -euo pipefail

: "${JOB_NAME:?Missing JOB_NAME}"
: "${RESOURCE_GROUP:?Missing RESOURCE_GROUP}"
: "${MIGRATOR_IMAGE:?Missing MIGRATOR_IMAGE}"

container_name="${CONTAINER_NAME:-migrator}"
read -r -a migration_args <<< "${MIGRATION_COMMAND:-migrate}"
poll_interval_seconds="${POLL_INTERVAL_SECONDS:-10}"
timeout_seconds="${TIMEOUT_SECONDS:-1800}"

execution_name=""

stop_execution() {
  if [[ -n "${execution_name}" ]]; then
    echo "Cancelled. Stopping execution ${execution_name} so it cannot outlive this step."
    az containerapp job stop \
      --name "${JOB_NAME}" \
      --resource-group "${RESOURCE_GROUP}" \
      --job-execution-name "${execution_name}" \
      --output none || echo "Could not stop ${execution_name}. Check the job in the portal."
  fi

  exit 1
}

trap stop_execution INT TERM

echo "Pointing ${JOB_NAME} at ${MIGRATOR_IMAGE}"

az containerapp job update \
  --name "${JOB_NAME}" \
  --resource-group "${RESOURCE_GROUP}" \
  --image "${MIGRATOR_IMAGE}" \
  --output none

execution_name=$(az containerapp job start \
  --name "${JOB_NAME}" \
  --resource-group "${RESOURCE_GROUP}" \
  --args "${migration_args[@]}" \
  --query name \
  --output tsv)

if [[ -z "${execution_name}" ]]; then
  echo "Could not determine the execution name for the migration run."
  exit 1
fi

echo "Started execution ${execution_name}"

dump_logs() {
  echo "--- migration logs (${execution_name}) ---"
  az containerapp job logs show \
    --name "${JOB_NAME}" \
    --resource-group "${RESOURCE_GROUP}" \
    --execution "${execution_name}" \
    --container "${container_name}" \
    --tail 200 || echo "Logs are unavailable. Check the job execution in the portal."
}

deadline=$((SECONDS + timeout_seconds))

while [[ "${SECONDS}" -lt "${deadline}" ]]; do
  status=$(az containerapp job execution show \
    --name "${JOB_NAME}" \
    --resource-group "${RESOURCE_GROUP}" \
    --job-execution-name "${execution_name}" \
    --query properties.status \
    --output tsv)

  case "${status}" in
    Succeeded)
      dump_logs
      echo "Migration succeeded."
      exit 0
      ;;
    Failed | Degraded | Cancelled)
      dump_logs
      echo "Migration execution ${execution_name} ended as ${status}."
      exit 1
      ;;
    *)
      echo "Execution ${execution_name} is ${status}, waiting ${poll_interval_seconds}s..."
      sleep "${poll_interval_seconds}"
      ;;
  esac
done

dump_logs
echo "Migration execution ${execution_name} did not finish within ${timeout_seconds}s."
exit 1
