# SPDX-License-Identifier: GPL-3.0-only
add_test(
  NAME core.hello
  COMMAND "${CMAKE_COMMAND}"
    "-DCORE=$<TARGET_FILE:WinTkaa.Core>"
    -P "${CMAKE_CURRENT_SOURCE_DIR}/CoreSmoke.cmake"
)
set_tests_properties(core.hello PROPERTIES TIMEOUT 10)

add_executable(wintkaa_protocol_tests ProtocolTests.cpp)
target_compile_features(wintkaa_protocol_tests PRIVATE cxx_std_23)
target_link_libraries(wintkaa_protocol_tests PRIVATE wintkaa_contracts GTest::gtest_main)
add_test(NAME core.protocol COMMAND wintkaa_protocol_tests)
set_tests_properties(core.protocol PROPERTIES WORKING_DIRECTORY "${PROJECT_SOURCE_DIR}/shared/protocol" TIMEOUT 15)
