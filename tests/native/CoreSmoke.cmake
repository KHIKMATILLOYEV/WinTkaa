# SPDX-License-Identifier: GPL-3.0-only
execute_process(
  COMMAND "${CORE}"
  RESULT_VARIABLE result
  OUTPUT_VARIABLE output
  ERROR_VARIABLE stderr
  OUTPUT_STRIP_TRAILING_WHITESPACE
)
if(NOT result STREQUAL "0" OR NOT output STREQUAL "WinTkaa.Core M02")
  message(FATAL_ERROR "Core smoke failed (${result}): ${output}\n${stderr}")
endif()
