# UI Enhancements

## Chat Status Bar
Universal status bar for entire UI

These will all be on one line at the top of the chat window.
Add a visor at the top that has all the AI info and option buttons called chat status bar:
- Engine Text label w The current engine being used (Gemini or OpenCode) and a green light indicator showing it's online. Keep this updated live every 6 seconds that we are online.
- Agent - Text lbl w the current agent from the list of agents available for that engine
- Tokens - Text label Current token count for the chat Ex: 100/400k Tokens
- Temp - Text input label (editable) Current temperature setting for the engine (0-100) Validated and live updated on change
- Clear - A button that will clear the entire chat history (context)
- Compact - This button will compact the chat history by removing unnecessary messages by using the agent to summurize the chat for the current task and needed sorrounding context but clearing the rest.

## Chat box
Where the magic happens

- We need an indicator saying that the response is processing. I want some particle effect spinning in a wild circle like a blackhole
- Lets give the bubbles a slide in effect from the left for AI and right for user. Make them fade in as well as have some particle effect like sparkles when they appear.
- Let the text inside the bubbles be copyable by the user with the mouse. 
- Make the timestamp be black and a little bigger font size.
- Lets make the text input box be 3 lines high by default and expand as needed up to 10 lines. Add a small shadow around the input box as well.
- Add icons to all the buttons including send button, make them modern and sleek rounded as well.


## Project
This is where u will see the statstistics, layout, contents in the project folder. 

- There will be a file tree view on the left pane
- The file tree view will allow expanding and collapsing folders to see their contents.
- Below the file tree view will be the folder contents view with a list of icons for the different files in the selected folder. The vertical divider between the two panes will be draggable to adjust the height between each pane.
- The folder contents view will allow selecting files to view their contents on the right pane by double clicking them. Only one file can be viewed at a time.
- There will be a file viewer on the right pane. Both panes will be adjustable in size by dragging the divider.
- The file viewer will have syntax highlighting for code files and a preview for images and text files.
- The file viewer will have 3 buttons at the top.
- An edit button that fires up the configured external editor for that file.
- A backup button that creates a backup copy of the file in a backups folder inside the project folder with a timestamp.
- A git button that commits the current file to the configured git repository with a commit message prompt.

## Console

This is where u will see the shell commands output and be able to run shell commands. It will also track errors and warnings from the project files. It will have the entire history of commands run in this session. These will also be cached to a log file in the application folder. That way there is a historical log of all commands run in the console. This will make it easier to debug issues and track changes and correct them if needed.

- There will be a large text area that displays the output of shell commands run in the console.
- Below the output area will be a text input box where the user can type shell commands to run.
- There will be a run button next to the input box that executes the command when clicked. It will display the command. Verify it's syntax then ask if you want to run it on a manual type in.
- The output area will have a clear button at the top that clears the output history. This will not remove the cached log file.
- The output area will have a save button at the top that saves the current output history to a user specified file.
- Errors from the application and errors from running commands to cli apps will appear here with timestamps and the traceback of where the command was run from. Chat session, manual, other places.
- Warnings from the application and warnings from running commands to cli apps will appear here with timestamps and the traceback of where the command was run from. Chat session, manual, other places.


## Options
- Chat Font - Make a font drop down box that is populated w 9 popular fonts.
- Size - Make a font size slider with text label indicator. Starting from 7 up to 36 font size.
- Bubble Colors - Make 2 color pickers that let the user select the bubble colors for user and AI separately.
- Text color - Color picker for each bubble that chooses text color
- Background Color - Make a color picker that lets the user select the chat background color.
- Timestamp Toggle - A toggle switch that lets the user turn timestamps on or off.
- There is a graphical glitch on the file pickers that i dont know what it is.
- Make all the options live update as they are changed without needing to save or apply.


# Background Tasks

## HandleBackgroundShell
HandleBackgroundShell(): This function will manage any background shell commands that need to be executed without blocking the main application thread. It will monitor a queue of shell commands, execute them asynchronously, and handle their output or errors appropriately. This ensures that long-running shell operations do not interfere with the user interface responsiveness.
- This will be useful in the Console tab when running shell commands.
- This will be useful in the Project tab when opening files in external editors.
- This will be useful in the Project tab when creating backups of files.
- This will be useful in the Project tab when committing files to git repositories.
- It will be useful when we integrate AI tools that require shell commands to run in the background.

## HandleBackgroundTask
An async task handler that ensures tasks are managed and not blocking the ui ever.

- This will be accomplished by calling to this fucntion and sending it the task
- it will make sure it doenst block the ui
- it can be used universally

## AnimateVortex
Make a cool animation for when the chat is being responded to

- Particle effects whirl like waves in a whirlpool
- Handle in the back to not block ui
- Color scheme used that matches the config chat colors
