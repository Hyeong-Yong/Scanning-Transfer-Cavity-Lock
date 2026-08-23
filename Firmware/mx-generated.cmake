# CM7-only top-level build. The STM32H747 device remains physically dual-core,
# but this project does not configure, build, wake or communicate with CM4.
set(ST_MULTICONTEXT CM7_ONLY CACHE STRING "Active firmware context" FORCE)
message("   Build context: CM7 only")
ExternalProject_Add(stm32h747_STCL_CM7
    BINARY_DIR                  ${CMAKE_SOURCE_DIR}/CM7/build/${CMAKE_BUILD_TYPE}
    SOURCE_DIR                  ${PROJECT_SOURCE_DIR}/CM7
    PREFIX                      CM7
    CONFIGURE_HANDLED_BY_BUILD  true
    INSTALL_COMMAND             ""
    CMAKE_ARGS                  -DCMAKE_EXPORT_COMPILE_COMMANDS=ON -DCMAKE_TOOLCHAIN_FILE=${CMAKE_TOOLCHAIN_FILE} -DCMAKE_BUILD_TYPE=${CMAKE_BUILD_TYPE}
    BUILD_ALWAYS                true
)

set_property(DIRECTORY APPEND PROPERTY ADDITIONAL_CLEAN_FILES
             "${CMAKE_SOURCE_DIR}/CM7/build/${CMAKE_BUILD_TYPE}")
set(ST_CM7_PROJECT_BUILD_TARGET
    ${CMAKE_SOURCE_DIR}/CM7/build/${CMAKE_BUILD_TYPE}/stm32h747_CM7${CMAKE_EXECUTABLE_SUFFIX_CXX}
    CACHE FILEPATH "Path to CM7 firmware target")
