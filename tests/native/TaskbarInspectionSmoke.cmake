# SPDX-License-Identifier: GPL-3.0-only
cmake_minimum_required(VERSION 3.31)

execute_process(COMMAND "${CORE}" --inspect-taskbars
  RESULT_VARIABLE status OUTPUT_VARIABLE report ERROR_VARIABLE errors TIMEOUT 12)
if(NOT status STREQUAL "0")
  message(FATAL_ERROR "Taskbar inspection failed (${status}): ${errors}")
endif()
string(JSON inspection GET "${report}" inspection)
string(JSON write_allowed GET "${report}" writeAllowed)
string(JSON panels_type TYPE "${report}" taskbars)
string(JSON accessibility GET "${report}" accessibilityStatus)
set(result_states inspected noTaskbars unavailable)
if(NOT inspection STREQUAL "uiAutomation" OR NOT write_allowed STREQUAL "OFF"
   OR NOT panels_type STREQUAL "ARRAY" OR NOT accessibility IN_LIST result_states)
  message(FATAL_ERROR "Unexpected taskbar inspection report: ${report}")
endif()
