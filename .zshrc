export NVM_DIR="$HOME/.nvm"
[ -s "$NVM_DIR/nvm.sh" ] && \. "$NVM_DIR/nvm.sh"  # This loads nvm
[ -s "$NVM_DIR/bash_completion" ] && \. "$NVM_DIR/bash_completion"
export JAVA_HOME=$(/usr/libexec/java_home -v 21)

export ANDROID_HOME="$HOME/Library/Android/sdk"
export PATH="$PATH:ANDROID_HOME/platform-tools"

# >>> MAUI Android SDK Environment >>>
export ANDROID_HOME='/Users/alexmartinez/Library/Developer/Android/sdk'
export ANDROID_SDK_ROOT='/Users/alexmartinez/Library/Developer/Android/sdk'
export JAVA_HOME='/Library/Java/JavaVirtualMachines/temurin-25.jdk/Contents/Home'
# <<< MAUI Android SDK Environment <<<


export STM32CubeMX_PATH=/Applications/STM32CubeMX.app/Contents/Resources

# dotnetup: begin
if [ -x '/Users/alexmartinez/.dotnetup/dotnetup' ]; then
    eval "$('/Users/alexmartinez/.dotnetup/dotnetup' env script --shell zsh --dotnet --dotnetup)"
fi
# dotnetup: end

export DOTNET_ROOT="$HOME/dotnet"
export PATH="$DOTNET_ROOT:$PATH"
