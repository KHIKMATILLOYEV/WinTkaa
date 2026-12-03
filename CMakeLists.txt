# SPDX-License-Identifier: GPL-3.0-only
cmake_minimum_required(VERSION 3.31.6)
project(WinTkaa VERSION 0.1.0 LANGUAGES CXX)

include(cmake/Dependencies.cmake)
enable_testing()
add_subdirectory(src/core)
add_subdirectory(tests/native)
