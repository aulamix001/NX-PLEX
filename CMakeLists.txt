cmake_minimum_required(VERSION 3.22)
project(NXPLEX VERSION 0.1.0 LANGUAGES C CXX)

include(FetchContent)
FetchContent_Declare(JUCE
    GIT_REPOSITORY https://github.com/juce-framework/JUCE.git
    GIT_TAG 29396c22c93392d6738e021b83196283d6e4d850
    GIT_SHALLOW FALSE)
FetchContent_MakeAvailable(JUCE)

juce_add_plugin(NXPLEX
    COMPANY_NAME "NX-PLEX"
    BUNDLE_ID com.nxplex.audio
    PLUGIN_MANUFACTURER_CODE Nxpl
    PLUGIN_CODE Nxfx
    FORMATS VST3
    PRODUCT_NAME "NX-PLEX"
    VST3_CATEGORIES Fx
    COPY_PLUGIN_AFTER_BUILD FALSE)

target_sources(NXPLEX PRIVATE Source/PluginProcessor.cpp)
target_compile_features(NXPLEX PRIVATE cxx_std_17)
target_compile_definitions(NXPLEX PRIVATE
    JUCE_WEB_BROWSER=0
    JUCE_USE_CURL=0
    JUCE_VST3_CAN_REPLACE_VST2=0)
target_link_libraries(NXPLEX PRIVATE
    juce::juce_audio_processors
    juce::juce_recommended_config_flags)
