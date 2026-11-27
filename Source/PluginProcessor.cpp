#include <juce_audio_processors/juce_audio_processors.h>

namespace
{
class NXPLEXProcessor final : public juce::AudioProcessor
{
public:
    NXPLEXProcessor()
        : AudioProcessor(BusesProperties()
              .withInput("Input", juce::AudioChannelSet::stereo(), true)
              .withOutput("Output", juce::AudioChannelSet::stereo(), true)),
          parameters(*this, nullptr, "NXPLEX",
                     { std::make_unique<juce::AudioParameterFloat>(
                         juce::ParameterID { "gain", 1 }, "Ganho (dB)",
                         juce::NormalisableRange<float> { -60.0f, 12.0f, 0.1f }, 0.0f) })
    {
    }

    const juce::String getName() const override { return "NX-PLEX"; }
    bool acceptsMidi() const override { return false; }
    bool producesMidi() const override { return false; }
    bool isMidiEffect() const override { return false; }
    double getTailLengthSeconds() const override { return 0.0; }

    int getNumPrograms() override { return 1; }
    int getCurrentProgram() override { return 0; }
    void setCurrentProgram(int) override {}
    const juce::String getProgramName(int) override { return {}; }
    void changeProgramName(int, const juce::String&) override {}

    bool isBusesLayoutSupported(const BusesLayout& layout) const override
    {
        const auto output = layout.getMainOutputChannelSet();
        return (output == juce::AudioChannelSet::mono()
                || output == juce::AudioChannelSet::stereo())
               && layout.getMainInputChannelSet() == output;
    }

    void prepareToPlay(double sampleRate, int) override
    {
        gain.reset(sampleRate, 0.02);
        gain.setCurrentAndTargetValue(readGain());
    }

    void releaseResources() override {}

    void processBlock(juce::AudioBuffer<float>& buffer, juce::MidiBuffer&) override
    {
        juce::ScopedNoDenormals noDenormals;
        gain.setTargetValue(readGain());
        gain.applyGain(buffer, buffer.getNumSamples());
    }

    bool hasEditor() const override { return true; }

    juce::AudioProcessorEditor* createEditor() override
    {
        return new juce::GenericAudioProcessorEditor(*this);
    }

    void getStateInformation(juce::MemoryBlock& destination) override
    {
        if (auto xml = parameters.copyState().createXml())
            copyXmlToBinary(*xml, destination);
    }

    void setStateInformation(const void* data, int size) override
    {
        if (auto xml = getXmlFromBinary(data, size))
            if (xml->hasTagName(parameters.state.getType()))
                parameters.replaceState(juce::ValueTree::fromXml(*xml));
    }

private:
    float readGain() const
    {
        return juce::Decibels::decibelsToGain(gainDb->load(std::memory_order_relaxed));
    }

    juce::AudioProcessorValueTreeState parameters;
    const std::atomic<float>* gainDb = parameters.getRawParameterValue("gain");
    juce::SmoothedValue<float> gain;
};
}

juce::AudioProcessor* JUCE_CALLTYPE createPluginFilter()
{
    return new NXPLEXProcessor();
}
