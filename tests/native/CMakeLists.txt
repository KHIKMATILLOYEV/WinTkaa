# SPDX-License-Identifier: GPL-3.0-only
add_test(
  NAME core.hello
  COMMAND "${CMAKE_COMMAND}"
    "-DCORE=$<TARGET_FILE:WinTkaa.Core>"
    -P "${CMAKE_CURRENT_SOURCE_DIR}/CoreSmoke.cmake"
)
set_tests_properties(core.hello PROPERTIES TIMEOUT 10)
